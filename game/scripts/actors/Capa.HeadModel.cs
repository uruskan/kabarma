using Godot;

namespace Kabarma.Game;

/// <summary>
/// nesne akisi: takili basligin Tripo modeli Capa'nin namlu ucuna oturur (namlu cercevesi: +Z ileri, +Y ust).
/// Model yoksa (henuz uretilmedi) hicbir sey takilmaz; Capa tek modeliyle kalir.
/// </summary>
public partial class Capa
{
    static readonly string[] HeadModelIds =
    {
        "baslik_kazma", "baslik_bicme", "baslik_toprak", "baslik_sulama", "baslik_cekim", "baslik_tirpan_isini", "baslik_civi_tabancasi",
        "baslik_alev_puskurtecu", "baslik_havan", "baslik_ark", "baslik_tohum_makinalisi", "baslik_ayaz_lazeri", "baslik_yercekimi", "baslik_maya_topu",
    };
    /// <summary>Basligin namlu cercevesindeki kutusu (m): uc namluya oturur, 0.26 m ileri uzanir.</summary>
    static readonly Aabb HeadBox = new(new Vector3(-0.11f, -0.11f, -0.06f), new Vector3(0.22f, 0.22f, 0.26f));
    Node3D _headModel;
    Head _headModelFor = (Head)(-1);

    /// <summary>Basligin modelini gunceller (Select ve ilk Process); namlu dugumu degisirse yeniden takar.</summary>
    void ShowHeadModel()
    {
        var muzzle = _d?.Player?.Muzzle;
        if (muzzle == null || (_headModelFor == Current && (_headModel == null || (IsInstanceValid(_headModel) && _headModel.GetParent() == muzzle)))) return;
        if (IsInstanceValid(_headModel)) _headModel.QueueFree();
        _headModel = null;
        _headModelFor = Current;
        int i = (int)Current;
        if (i < 0 || i >= HeadModelIds.Length) return;
        _headModel = NesneModels.Attach(HeadModelIds[i], HeadBox, float.NaN); // on yon olculur: ince uc namlu +Z
        if (_headModel != null) muzzle.AddChild(_headModel);
    }
}
