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
import shutil
import subprocess
import sys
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
MAX_VARIANTS = 4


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
    files = []
    for f in rec.get("files") or []:
        p = Path(f)
        if not p.is_absolute():
            p = PROD / f
        if p.is_dir():
            files += sorted(x for x in p.rglob("*") if x.suffix.lower() in EXTS)
        elif p.suffix.lower() in EXTS and p.exists():
            files.append(p)
    if not files:
        _, asset, _kind = rec["id"].split("/", 2)
        for d in (OUT / asset, OUT / rec["id"].replace("/", "__"), PROD / "ses" / rec["id"].replace("/", "__")):
            if d.is_dir():
                files += sorted(x for x in d.rglob("*") if x.suffix.lower() in EXTS)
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


def check(path, data):
    """(gecti mi, sonuc, son yol): KALDI ise duzeltmeyi dener ve yeniden denetler."""
    verdicts = []
    r, _ = qc.check_file(path, data, verdicts)
    if not any(c["level"] == "KALDI" for c in r["checks"]):
        return True, r, path
    if qc.needs_fix(r):
        fixed = qc.fix(path, r, STAGE / "_fix")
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
            passed, r, final = check(staged, data)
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
                tracks = group.values() if isinstance(group, dict) and "file" not in group else [group]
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
