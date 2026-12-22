using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Bir ürünün stok geçmişi: Malı kim getirdi, kim götürdü, işlemi kim kaydetti?
public class StokHareketForm : TemelForm
{
    private readonly int _urunId;
    private readonly GridControl _grid;
    private readonly GridView _gv;

    public StokHareketForm(Urun urun)
    {
        _urunId = urun.Id;

        Text = $"Stok Hareketleri: {urun.UrunKodu} - {urun.Ad}";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ClientSize = new Size(1000, 560);
        MinimumSize = new Size(760, 420);

        (_grid, _gv) = Tablo(aramaKutusu: true);
        Sutun(_gv, nameof(StokHareketSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gv, nameof(StokHareketSatiri.Islem), "İşlem");
        Sutun(_gv, nameof(StokHareketSatiri.Degisim), "Miktar", "+#,0;-#,0;0");
        Sutun(_gv, nameof(StokHareketSatiri.Kisi), "Getiren / götüren");
        Sutun(_gv, nameof(StokHareketSatiri.Kaydeden), "Kaydeden");
        if (Servis<OturumBilgisi>().YetkiVarMi(Yetki.KarGoruntule))
            Sutun(_gv, nameof(StokHareketSatiri.BirimMaliyet), "Maliyet (TL)", "N2");
        Sutun(_gv, nameof(StokHareketSatiri.Aciklama), "Açıklama");
        _gv.Columns[nameof(StokHareketSatiri.Tarih)].Width = 130;
        _gv.Columns[nameof(StokHareketSatiri.Islem)].Width = 60;
        _gv.Columns[nameof(StokHareketSatiri.Degisim)].Width = 65;
        _gv.Columns[nameof(StokHareketSatiri.Kisi)].Width = 150;
        _gv.Columns[nameof(StokHareketSatiri.Kaydeden)].Width = 140;
        _gv.Columns[nameof(StokHareketSatiri.Aciklama)].Width = 210;

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Padding = new Padding(14) };
        yerlesim.Controls.Add(_grid, 0, 0);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    private async Task YukleAsync()
    {
        try
        {
            var sonuc = await Servis<StokHareketServisi>().UrunHareketleriAsync(_urunId);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _grid.DataSource = sonuc.Veri;
        }
        catch (Exception ex)
        {
            Hata("Stok hareketleri yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }
}
