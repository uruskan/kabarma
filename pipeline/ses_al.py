"""Uretilen sesleri oyuna alir (ses akisi, 1 Aralik 2026). Tekrar tekrar kosulabilir: alinmis is atlanir.

F:/KabarmaUretim/defter.jsonl'de "done" olan her "ses/..." isi icin:
  sfx   ses/<ses>/sfx            -> game/assets/audio/sfx/<ses>_<n>.mp3 (n = 1..4)
  music ses/muzik_<parca>/music  -> game/assets/audio/music/<parca>.mp3
  tts   ses/suna_<dil>_<replik>/tts -> game/assets/audio/voice/<dil>/<replik>.mp3
Her dosya pipeline/audio_qc.py ile denetlenir; KALDI duzeltilebiliyorsa (sessizlik, tepe, dongu dikisi) duzeltilir,
duzelmiyorsa alinmaz. Hic dosyasi gecmeyen is icin kuyruga "retry" satiri yazilir. Alinan sesin ses.json satiri
placeholder=false, source="elevenlabs-web" olur; muzik durumu (music2) da oyle. Lisans kaydi pipeline/licenses.md,
denetim raporu progress/varlik/ses/.

  python pipeline/ses_al.py            # al
  python pipeline/ses_al.py --dry-run  # yalniz neyin alinacagini yaz
"""
import argparse
import datetime
import json
import math
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audio_qc as qc  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
PROD = Path(r"F:\KabarmaUretim")
LEDGER = PROD / "defter.jsonl"
QUEUE = PROD / "kuyruk" / "ses.jsonl"
OUT = PROD / "ses" / "ses"
STAGE = PROD / "ses" / "_stage"
AUDIO = ROOT / "game" / "assets" / "audio"
SES_JSON = ROOT / "game" / "data" / "ses.json"
STATE = ROOT / "progress" / "varlik" / "ses" / "alindi.json"
REPORT = ROOT / "progress" / "varlik" / "ses"
LICENSES = ROOT / "pipeline" / "licenses.md"
EXTS = (".mp3", ".wav", ".ogg", ".flac", ".m4a")
STEM_EXTS = EXTS + (".zip",)
MAX_VARIANTS = 4
STEM_ROLES = [
    ("1", ("bass", "sub", "low")),
    ("2", ("drum", "perc", "beat", "kick")),
    ("3", ("other", "melody", "synth", "guitar", "piano", "lead", "inst", "vocal")),
]


def ledger():
    """Her is icin son kayit (defter ekleme sirasiyla yazilir)."""
    last = {}
    if LEDGER.exists():
        for line in LEDGER.read_text(encoding="utf-8").splitlines():
            line = line.strip()
            if not line:
                continue
            try:
                r = json.loads(line)
            except json.JSONDecodeError:
                continue
            if str(r.get("id", "")).startswith("ses/"):
                last[r["id"]] = r
    return last


def sources(rec):
    """Isin ses dosyalari: defterdeki 'files', yoksa cikti klasoru (id'deki / yerine __ ya da varlik klasoru)."""
    allow = STEM_EXTS if "kabarma_set" in rec.get("id", "") else EXTS
    files = []
    for f in rec.get("files") or []:
        p = Path(f)
        if not p.is_absolute():
            p = PROD / f
        if p.is_dir():
            files += sorted(x for x in p.rglob("*") if x.suffix.lower() in allow)
        elif p.suffix.lower() in allow and p.exists():
            files.append(p)
    if not files:
        _, asset, _kind = rec["id"].split("/", 2)
        for d in (OUT / asset, OUT / rec["id"].replace("/", "__"), PROD / "ses" / rec["id"].replace("/", "__")):
            if d.is_dir():
                files += sorted(x for x in d.rglob("*") if x.suffix.lower() in allow)
    seen, out = set(), []
    for f in files:
        if f.resolve() not in seen:
            seen.add(f.resolve())
            out.append(f)
    return out


def to_mp3(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    if src.suffix.lower() == ".mp3":
        shutil.copyfile(src, dst)
        return True
    r = subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(src), "-c:a", "libmp3lame", "-q:a", "2", str(dst)],
                       capture_output=True, text=True)
    return r.returncode == 0 and dst.exists()


def check(path, data, sub="sfx"):
    """(gecti mi, sonuc, son yol): KALDI ise duzeltmeyi dener ve yeniden denetler."""
    verdicts = []
    r, _ = qc.check_file(path, data, verdicts)
    if not any(c["level"] == "KALDI" for c in r["checks"]):
        return True, r, path
    if qc.needs_fix(r):
        fixed = qc.fix(path, r, STAGE / "_fix" / sub)
        if fixed:
            v2 = []
            r2, _ = qc.check_file(fixed, data, v2)
            if not any(c["level"] == "KALDI" for c in r2["checks"]):
                return True, r2, Path(fixed)
            return False, r2, Path(fixed)
    return False, r, path


def target(job_id):
    """(tur, hedef klasor, kok ad, kimlik)."""
    _, asset, kind = job_id.split("/", 2)
    if kind == "sfx":
        return "sfx", AUDIO / "sfx", asset, asset
    if kind == "music":
        name = asset.removeprefix("muzik_")
        return "music", AUDIO / "music", name, name
    if kind.startswith("tts"):  # tts2...: yeniden uretim (ayni hedef)
        if asset == "suna_probe":
            return "probe", None, None, asset
        _, lang, line = asset.split("_", 2)
        return "tts", AUDIO / "voice" / lang, line, line
    return kind, None, None, asset


def split_complementary_layers(src, outs):
    """
    Tek tam stereo Kabarma parcasini sifir-fazli tamamlayici 3 katmana boler (L1 + L2 + L3 == kaynak, birebir ayni
    ornek sayisi, sifir faz iptali):
      1: Alt taban (<260-520 Hz) + orta-mono (%35)  -> gergin davul/bas nabzi
      2: Kalan orta-mono (%65) + orta-yan (%50)     -> baglama/ritim govdesi
      3: Tiz (>1600-2800 Hz) + kalan orta-yan (%50) -> zurna/sentez dorugu ve tam stereo acilim
    """
    import numpy as np
    sr = int(qc.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=sample_rate", "-of", "csv=p=0", str(src)]).stdout.strip() or "44100")
    raw = subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", str(src), "-ac", "2", "-ar", str(sr), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    stereo = np.frombuffer(raw, dtype="<f4").reshape(-1, 2).astype(np.float64)
    n = stereo.shape[0]
    freqs = np.fft.rfftfreq(n, 1.0 / sr)
    w_low = np.ones_like(freqs)
    m1 = (freqs > 260.0) & (freqs < 520.0)
    w_low[m1] = 0.5 * (1.0 + np.cos(math.pi * (freqs[m1] - 260.0) / 260.0))
    w_low[freqs >= 520.0] = 0.0
    w_high = np.zeros_like(freqs)
    m2 = (freqs > 1600.0) & (freqs < 2800.0)
    w_high[m2] = 0.5 * (1.0 - np.cos(math.pi * (freqs[m2] - 1600.0) / 1200.0))
    w_high[freqs >= 2800.0] = 1.0
    w_mid = np.clip(1.0 - w_low - w_high, 0.0, 1.0)

    L, R = stereo[:, 0], stereo[:, 1]
    M, S = 0.5 * (L + R), 0.5 * (L - R)
    FL, FR, FM, FS = np.fft.rfft(L), np.fft.rfft(R), np.fft.rfft(M), np.fft.rfft(S)
    low_l, low_r = np.fft.irfft(FL * w_low, n), np.fft.irfft(FR * w_low, n)
    high_l, high_r = np.fft.irfft(FL * w_high, n), np.fft.irfft(FR * w_high, n)
    mid_m, mid_s = np.fft.irfft(FM * w_mid, n), np.fft.irfft(FS * w_mid, n)

    layers = [
        np.stack([low_l + 0.35 * mid_m, low_r + 0.35 * mid_m], axis=1),
        np.stack([0.65 * mid_m + 0.5 * mid_s, 0.65 * mid_m - 0.5 * mid_s], axis=1),
        np.stack([high_l + 0.5 * mid_s, high_r - 0.5 * mid_s], axis=1),
    ]
    # Toplam/tek katman tepe mp3 kodlama sonrasi da -1 dBTP altinda kalsin (-2 dB pay); ucu icin ortak olcek.
    peak = max(float(np.max(np.abs(x))) for x in layers + [stereo])
    scale = min(1.0, (10.0 ** (-2.0 / 20.0)) / max(peak, 1e-9))
    for arr, out in zip(layers, outs):
        out.parent.mkdir(parents=True, exist_ok=True)
        pcm32 = np.clip(arr * scale, -1.0, 1.0).astype("<f4").tobytes()
        subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(sr), "-ac", "2", "-i", "pipe:0",
                        "-c:a", "libmp3lame", "-q:a", "2", str(out)], input=pcm32, check=True)
    return outs


def ingest_kabarma_set(jid, stem, files, dest, data, ses, results):
    """
    Kabarma set 2/3: ElevenLabs web'den stem zip/dosyalari geldiyse gercek koklerden 3 katman toplar;
    tek tam stereo parca geldiyse dikis/tepe onarip sifir-fazli tamamlayici 3 katmana boler.
    """
    work = STAGE / "music" / stem
    if work.exists():
        shutil.rmtree(work)
    work.mkdir(parents=True, exist_ok=True)
    stem_files = []
    for f in files:
        if f.suffix.lower() == ".zip":
            with zipfile.ZipFile(f) as zf:
                for m in zf.infolist():
                    name = Path(m.filename).name
                    if name and not m.is_dir() and Path(name).suffix.lower() in EXTS:
                        p = work / "stems" / name
                        p.parent.mkdir(parents=True, exist_ok=True)
                        p.write_bytes(zf.read(m))
                        stem_files.append(p)
        elif f.suffix.lower() in EXTS:
            stem_files.append(f)

    outs = [work / f"{stem}_{i}.mp3" for i in (1, 2, 3)]
    used_stems = False
    if len(stem_files) >= 3:
        buckets = {"1": [], "2": [], "3": []}
        for sf in stem_files:
            tp = qc.ebur128(sf)["true_peak_dbtp"]
            if tp is None or tp < -60.0:
                continue
            low = sf.stem.lower()
            slot = next((k for k, words in STEM_ROLES if any(w in low for w in words)), "3")
            buckets[slot].append(sf)
        if all(buckets.values()):
            import numpy as np
            counts = {sf: qc.native(sf)[1] for v in buckets.values() for sf in v}
            min_n = min(counts.values())
            sr = int(qc.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries", "stream=sample_rate", "-of", "csv=p=0", str(buckets["1"][0])]).stdout.strip() or "44100")
            raw_layers = []
            for i, k in enumerate(("1", "2", "3")):
                cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y"]
                for sf in buckets[k]:
                    cmd += ["-i", str(sf)]
                cut = "".join(f"[{j}:a]atrim=end_sample={min_n},asetpts=PTS-STARTPTS[s{j}];" for j in range(len(buckets[k])))
                tail = (f"{''.join(f'[s{j}]' for j in range(len(buckets[k])))}amix=inputs={len(buckets[k])}:normalize=0:duration=first[o]"
                        if len(buckets[k]) > 1 else "[s0]anull[o]")
                cmd += ["-filter_complex", cut + tail, "-map", "[o]", "-ac", "2", "-ar", str(sr), "-f", "f32le", "-"]
                buf = subprocess.run(cmd, capture_output=True, check=True).stdout
                raw_layers.append(np.frombuffer(buf, dtype="<f4").reshape(-1, 2).astype(np.float64))
            n_common = min(x.shape[0] for x in raw_layers)
            raw_layers = [x[:n_common] for x in raw_layers]
            total_st = raw_layers[0] + raw_layers[1] + raw_layers[2]
            # Ortak bas/son sessizligi kirp (tum katmanlarda birebir ayni ornek araligi)
            thr = 10.0 ** (qc.LIMITS["silence_dbfs"] / 20.0)
            active = np.where(np.max(np.abs(total_st), axis=1) > thr)[0]
            if active.size > 0:
                s0 = max(0, int(active[0]) - int(0.01 * sr)) if active[0] > int(0.05 * sr) else 0
                e0 = min(n_common, int(active[-1]) + 1 + int(0.02 * sr)) if (n_common - 1 - active[-1]) > int(0.15 * sr) else n_common
                if e0 - s0 >= int(60.0 * sr):
                    raw_layers = [x[s0:e0] for x in raw_layers]
                    total_st = total_st[s0:e0]
            # Yalniz toplamin dikisi bozuksa 3 katmana ortak esit-guclu capraz gecis uygula (en temiz c'yi sec)
            def _sum_seam_ok(tot):
                mono = np.clip(0.5 * (tot[:, 0] + tot[:, 1]), -1.0, 1.0)
                step_d = max(1, round(sr / qc.PCM_RATE))
                arr16 = qc.array.array("h", (mono[::step_d] * 32767.0).astype("<i2").tolist())
                sm = qc.seam(arr16, sr // step_d)
                lim = max(qc.LIMITS["seam_level_db"], sm.get("seam_ref_db") or 0.0)
                return ((sm["seam_level_db"] is None or sm["seam_level_db"] <= lim)
                        and (sm["seam_jump"] is None or sm["seam_jump"] <= qc.LIMITS["seam_jump"]))

            if not _sum_seam_ok(total_st):
                for xf_s in (0.5, 0.35, 0.75, 0.25):
                    c = min(int(xf_s * sr), total_st.shape[0] // 5)
                    if c < int(0.02 * sr):
                        continue
                    t_ang = np.linspace(0.0, 0.5 * math.pi, c, dtype=np.float64)[:, None]
                    fi, fo = np.sin(t_ang), np.cos(t_ang)
                    cand = [np.concatenate([x[-c:] * fo + x[:c] * fi, x[c:-c]], axis=0) for x in raw_layers]
                    cand_tot = cand[0] + cand[1] + cand[2]
                    if _sum_seam_ok(cand_tot) or xf_s == 0.25:
                        raw_layers, total_st = cand, cand_tot
                        break
            peak = max(float(np.max(np.abs(x))) for x in raw_layers + [total_st])
            scale = min(1.0, (10.0 ** (-2.0 / 20.0)) / max(peak, 1e-9))
            for arr, out in zip(raw_layers, outs):
                out.parent.mkdir(parents=True, exist_ok=True)
                pcm32 = np.clip(arr * scale, -1.0, 1.0).astype("<f4").tobytes()
                subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(sr), "-ac", "2", "-i", "pipe:0",
                                "-c:a", "libmp3lame", "-q:a", "2", str(out)], input=pcm32, check=True)
            used_stems = True

    if not used_stems:
        master_src = next((f for f in stem_files if f.suffix.lower() in EXTS), None)
        if master_src is None:
            return [], "ses dosyasi bulunamadi"
        master = work / f"{stem}_master.mp3"
        if not to_mp3(master_src, master):
            return [], f"cevrilemedi: {master_src.name}"
        # Once bas/son olu sessizligi kirp, sonra dongu dikisini onar, sonra 3 tamamlayici katmana bol.
        r0, _ = qc.check_file(master, data, [])
        lead0, tail0, dur0 = r0.get("lead_silence_s") or 0.0, r0.get("tail_silence_s") or 0.0, r0.get("duration_s") or 0.0
        if dur0 > 60.0 and (lead0 > 0.05 or tail0 > 0.15):
            s0 = max(0.0, lead0 - 0.01) if lead0 > 0.05 else 0.0
            e0 = dur0 - max(0.0, tail0 - 0.02) if tail0 > 0.15 else dur0
            if e0 - s0 >= 60.0:
                tr = work / f"{stem}_trim.mp3"
                res = qc.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", str(master),
                              "-af", f"atrim=start={s0:.3f}:end={e0:.3f},asetpts=PTS-STARTPTS", "-c:a", "libmp3lame", "-q:a", "2", str(tr)])
                if res.returncode == 0 and tr.exists() and tr.stat().st_size > 0:
                    master = tr
                    r0, _ = qc.check_file(master, data, [])
        need_xf = qc.seam_failed(r0) or (r0.get("seam_level_db") or 0.0) > qc.LIMITS["seam_level_db"]
        if need_xf:
            best_xf, best_score = None, (1, 1e9)
            for idx_x, xf_s in enumerate((0.5, 0.35, 0.75, 0.25, 1.0)):
                xf = work / f"{stem}_xf_{idx_x}.mp3"
                if qc.loop_xfade(master, xf, xfade_s=xf_s):
                    rx, _ = qc.check_file(xf, data, [])
                    score = (1 if qc.seam_failed(rx) else 0, rx.get("seam_level_db") if rx.get("seam_level_db") is not None else 999.0)
                    if score < best_score:
                        best_score, best_xf = score, xf
                    if score[0] == 0 and score[1] <= qc.LIMITS["seam_level_db"]:
                        break
            if best_xf is not None:
                master = best_xf
        split_complementary_layers(master, outs)

    # Gercek tempoyu olc ve ses.json kabarmaSets'e yaz ki MusicDirector vurus hizasini tam tutsun.
    pcms, layer_res, verdicts = {}, [], []
    for p in outs:
        r, a = qc.check_file(p, data, verdicts)
        r["source"] = str(files[0])
        layer_res.append(r)
        pcms[r["file"]] = a
    n_min = min(len(a) for a in pcms.values())
    total_pcm = qc.array.array("h", (max(-32768, min(32767, sum(pcms[r["file"]][i] for r in layer_res))) for i in range(n_min)))
    detected_bpm = qc.tempo(total_pcm, qc.PCM_RATE)
    if detected_bpm and 70.0 <= detected_bpm <= 190.0:
        for ks in ses.get("music2", {}).get("kabarmaSets", []):
            if ks.get("id") == stem:
                ks["bpm"] = round(detected_bpm, 1)
        for ks in data.get("music2", {}).get("kabarmaSets", []):
            if ks.get("id") == stem:
                ks["bpm"] = round(detected_bpm, 1)

    align_v = []
    qc.layer_alignment(layer_res, pcms, align_v, data, outs)
    results.extend(layer_res)
    bad = [c["msg"] for r in layer_res for c in r["checks"] if c["level"] == "KALDI"] + [v[1]["msg"] for v in align_v if v[1]["level"] == "KALDI"]
    if bad:
        return [], "; ".join(bad)
    dest.mkdir(parents=True, exist_ok=True)
    ok_files = []
    for p in outs:
        shutil.copyfile(p, dest / p.name)
        ok_files.append(str((dest / p.name).relative_to(ROOT)).replace("\\", "/"))
    for ks in ses.get("music2", {}).get("kabarmaSets", []):
        if ks.get("id") == stem:
            ks["placeholder"] = False
    print(f"  {stem}: 3 katman hazir ({'gercek kokler' if used_stems else 'tamamlayici 3-katman'}, bpm={detected_bpm})")
    return ok_files, ""


def write_retry(job_id, reason, have):
    rid = job_id.rsplit("/", 1)[0] + "/retry1"
    if rid in have:
        return False
    row = {"id": rid, "tool": "eleven", "kind": "retry", "prompt": "", "settings": {"ref": job_id, "reason": reason},
           "after": None, "priority": 5, "note": f"denetimden gecmedi: {reason}"}
    with QUEUE.open("a", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")
    have.add(rid)
    return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    qc.need("ffmpeg")
    qc.need("ffprobe")
    data = qc.load_data()
    state = json.loads(STATE.read_text(encoding="utf-8")) if STATE.exists() else {}
    have = {json.loads(l)["id"] for l in QUEUE.read_text(encoding="utf-8").splitlines() if l.strip()} if QUEUE.exists() else set()
    ses = json.loads(SES_JSON.read_text(encoding="utf-8"))
    rows = {r["id"]: r for r in ses.get("full", [])}
    took, failed, results, credits = [], [], [], 0
    for jid, rec in sorted(ledger().items()):
        if rec.get("status") != "done" or jid in state:
            continue
        kind, dest, stem, sid = target(jid)
        files = sources(rec)
        if kind == "probe":
            state[jid] = {"files": [str(f) for f in files], "time": rec.get("time"), "note": "Suna ses denemesi"}
            continue
        if dest is None or not files:
            print(f"ATLA {jid}: {'dosya yok' if not files else 'bilinmeyen tur ' + kind}")
            continue
        print(f"{jid}: {len(files)} dosya")
        if a.dry_run:
            continue
        if kind == "music" and stem.startswith("kabarma_set"):
            ok_files, fail_reason = ingest_kabarma_set(jid, stem, files, dest, data, ses, results)
            if not ok_files:
                if write_retry(jid, (fail_reason or "katman alinamadi")[:300], have):
                    print(f"  RETRY yazildi: {jid}")
                failed.append(jid)
                state[jid] = {"failed": True, "reason": (fail_reason or "katman alinamadi")[:300], "time": rec.get("time")}
                continue
            credits += int(rec.get("credits") or 0)
            took.append((jid, ok_files))
            state[jid] = {"files": ok_files, "time": rec.get("time"), "credits": rec.get("credits")}
            continue
        ok_files = []
        limit = MAX_VARIANTS if kind == "sfx" else 1
        for i, src in enumerate(files):
            if len(ok_files) >= limit:
                break
            n = len(ok_files) + 1
            name = f"{stem}_{n}.mp3" if kind == "sfx" else f"{stem}.mp3"
            sub = {"sfx": "sfx", "music": "music", "tts": "voice/" + dest.name}[kind]
            staged = STAGE / sub / name
            if not to_mp3(src, staged):
                print(f"  cevrilemedi {src}")
                continue
            passed, r, final = check(staged, data, sub)
            r["source"] = str(src)
            results.append(r)
            if not passed:
                print(f"  KALDI {src.name}: " + "; ".join(c["msg"] for c in r["checks"] if c["level"] == "KALDI"))
                continue
            dest.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(final, dest / name)
            ok_files.append(str((dest / name).relative_to(ROOT)).replace("\\", "/"))
        if not ok_files:
            reason = "; ".join(c["msg"] for r in results[-len(files):] for c in r["checks"] if c["level"] == "KALDI") or "dosya alinamadi"
            if write_retry(jid, reason[:300], have):
                print(f"  RETRY yazildi: {jid}")
            failed.append(jid)
            state[jid] = {"failed": True, "reason": reason[:300], "time": rec.get("time")}
            continue
        credits += int(rec.get("credits") or 0)
        took.append((jid, ok_files))
        state[jid] = {"files": ok_files, "time": rec.get("time"), "credits": rec.get("credits")}
        if kind == "sfx" and sid in rows:
            rows[sid].update({"placeholder": False, "source": "elevenlabs-web"})
        if kind == "music":
            for group in ses.get("music2", {}).values():
                tracks = group if isinstance(group, list) else (group.values() if isinstance(group, dict) and "file" not in group else [group])
                for t in tracks:
                    if isinstance(t, dict) and t.get("file", "").endswith(f"/{stem}.mp3"):
                        t["placeholder"] = False
    if a.dry_run:
        return 0
    STATE.parent.mkdir(parents=True, exist_ok=True)
    STATE.write_text(json.dumps(state, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    SES_JSON.write_text(json.dumps(ses, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    if results:
        rep = REPORT / f"qc_{datetime.datetime.now():%Y%m%d_%H%M%S}.md"
        lines = ["# Ses alma denetimi (pipeline/ses_al.py)", "", f"{len(took)} is alindi, {len(failed)} is KALDI (retry).", "",
                 "| Kaynak | Tur | Sure | Gercek tepe | En yuksek anlik | Sonuc |", "|---|---|---|---|---|---|"]
        for r in results:
            res = "; ".join(f"{c['level']} {c['check']}: {c['msg']}" for c in r["checks"]) or "gecti"
            lines.append(f"| {Path(r['source']).name} | {r['kind']} | {r['duration_s'] or 0:.2f} | {r['true_peak_dbtp']} | {r['lufs_m_max']} | {res} |")
        rep.write_text("\n".join(lines) + "\n", encoding="utf-8")
        print("rapor:", rep)
    if took:
        day = datetime.date.today().strftime("%d.%m.%Y")
        kinds = {}
        for jid, fs in took:
            kinds.setdefault(jid.rsplit("/", 1)[1], []).append(len(fs))
        what = ", ".join(f"{k}: {len(v)} is, {sum(v)} dosya" for k, v in kinds.items())
        with LICENSES.open("a", encoding="utf-8") as f:
            f.write(f"| {day} | ElevenLabs web (sahibin hesabi, uretim oturumu Brave'den) | ses.json/ses_al.py, ayrinti progress/varlik/ses/alindi.json | {what}; {credits} kredi (defter) | betikli denetimden gecti; dinleme sahipte |\n")
    print(f"alinan {len(took)}, KALDI {len(failed)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
