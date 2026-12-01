using BayiAI.Business.Servisler;
using DevExpress.XtraEditors;

namespace BayiAI.UI.Formlar;

// Ana sayfadaki özet kutucukları: Bugünkü siparişler, bekleyen işler, kritik stok, alacaklar.
// Veriyi RaporServisi.AnaEkranOzetiAsync hazırlıyor; bu kontrol sadece gösteriyor.
// Kutucuklar kodla oluşturuluyor (içerikleri veriye bağlı), o yüzden tasarım dosyası yok.
public class AnaSayfaKontrol : XtraUserControl
{
    public AnaSayfaKontrol(AnaEkranOzeti ozet, string adSoyad)
    {
        var baslik = Etiket($"Hoş geldiniz, {adSoyad}", 16F, FontStyle.Bold);
        baslik.AutoSizeMode = LabelAutoSizeMode.None;
        baslik.Dock = DockStyle.Top;
        baslik.Height = 48;

        // FlowLayoutPanel: İçine konan kutuları soldan sağa dizer, sığmazsa alt satıra geçer.
        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 8, 0, 0) };

        akis.Controls.Add(Kutu("Bugünkü siparişler", ozet.BugunSiparisSayisi.ToString(), $"{ozet.BugunSiparisTutari:N2} TL"));
        akis.Controls.Add(Kutu("Onay bekleyen", ozet.OnayBekleyen.ToString(), "sipariş", uyari: ozet.OnayBekleyen > 0));
        akis.Controls.Add(Kutu("Sevk bekleyen", ozet.SevkBekleyen.ToString(), "sipariş", uyari: ozet.SevkBekleyen > 0));
        akis.Controls.Add(Kutu("Kritik stok", ozet.KritikStokSayisi.ToString(), "ürün", uyari: ozet.KritikStokSayisi > 0));
        akis.Controls.Add(Kutu("Toplam alacak", $"{ozet.ToplamAlacak:N2}", "TL"));
        akis.Controls.Add(Kutu("Vadesi geçen alacak", $"{ozet.VadesiGecenAlacak:N2}", "TL", uyari: ozet.VadesiGecenAlacak > 0));

        // Sıra önemli: Önce Fill, sonra Top eklenir (WinForms yerleşim kuralı).
        Controls.Add(akis);
        Controls.Add(baslik);
    }

    // Tek bir özet kutusu: Üstte başlık, ortada büyük sayı, altta açıklama.
    // uyari: true ise sayı kırmızı yazılır (dikkat edilmesi gereken durum).
    private static Control Kutu(string baslik, string deger, string alt, bool uyari = false)
    {
        var panel = new PanelControl { Size = new Size(230, 120), Margin = new Padding(0, 0, 14, 14) };

        var lblBaslik = Etiket(baslik, 10F, FontStyle.Regular, Color.Gray);
        lblBaslik.Location = new Point(14, 12);

        var lblDeger = Etiket(deger, 20F, FontStyle.Bold, uyari ? Color.Firebrick : null);
        lblDeger.Location = new Point(14, 40);

        var lblAlt = Etiket(alt, 9F, FontStyle.Regular, Color.Gray);
        lblAlt.Location = new Point(14, 88);

        panel.Controls.AddRange(new Control[] { lblBaslik, lblDeger, lblAlt });
        return panel;
    }

    // Yazı tipi ve rengi ayarlanmış bir etiket üretir.
    // DevExpress'te Appearance ayarının etkili olması için Options.UseXxx = true yapılmalı.
    private static LabelControl Etiket(string metin, float boyut, FontStyle stil, Color? renk = null)
    {
        var lbl = new LabelControl { Text = metin };
        lbl.Appearance.Font = new Font("Segoe UI", boyut, stil);
        lbl.Appearance.Options.UseFont = true;
        if (renk is Color r)
        {
            lbl.Appearance.ForeColor = r;
            lbl.Appearance.Options.UseForeColor = true;
        }
        return lbl;
    }
}
