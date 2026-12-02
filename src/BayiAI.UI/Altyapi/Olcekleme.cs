namespace BayiAI.UI.Altyapi;

// Ekran ölçeği (DPI) yardımcıları.
// Windows'ta "Ölçek" %100 = 96 DPI, %125 = 120 DPI, %150 = 144 DPI, %200 = 192 DPI.
// Kodla kurduğumuz ekranlarda tüm ölçüleri %100'e göre yazıyoruz; bu sınıf onları gerçek ölçeğe göre büyütür.
public static class Olcekleme
{
    // Ölçeklenen kontroller (aynı kontrol iki kez büyütülmesin diye). ConditionalWeakTable: Kontrol kapanınca kayıt da silinir.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> _olceklenenler = new();

    // Kontrolü (ve içindeki her şeyi) ekran ölçeğine göre bir kez büyütür. Büyüttüyse true döner.
    // Designer'la yapılan ekranlar (AutoScaleDimensions dolu) Windows tarafından zaten ölçeklendiği için atlanır.
    public static bool KodlaKurulanaUygula(ContainerControl kontrol)
    {
        if (!kontrol.AutoScaleDimensions.IsEmpty) return false;
        if (_olceklenenler.TryGetValue(kontrol, out _)) return false;
        _olceklenenler.Add(kontrol, new object());

        float katsayi = kontrol.DeviceDpi / 96F;
        if (Math.Abs(katsayi - 1F) < 0.01F) return false;

        // Control.Scale: Konum, boyut, Margin/Padding ve TableLayoutPanel'in sabit satır/sütun ölçülerini büyütür.
        // Yazı tipleri zaten ölçeğe göre çizildiği için onlara dokunmaz.
        kontrol.Scale(new SizeF(katsayi, katsayi));

        // Otomatik boyutlu paneller varsayılan olarak "sadece büyü" (GrowOnly) modundadır: Büyütme sonrası bir daha
        // küçülmezler ve yan sütunu sıkıştırırlar. İçeriğe göre büyüyüp küçülebilsinler.
        foreach (var panel in Altindakiler(kontrol).OfType<Panel>().Where(p => p.AutoSize))
            panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        return true;
    }

    // Ekran yüklendikten SONRA kodla kurulan bir parçayı (ör. Raporlar'ın kutucukları) ekranla aynı oranda büyütür.
    // sahip: Parçanın ekleneceği ekran. Parçayı ekrana eklemeden önce çağırın.
    public static void SonradanEklenene(ContainerControl sahip, Control parca)
    {
        if (!_olceklenenler.TryGetValue(sahip, out _)) return;   // Ekran ölçeklenmediyse (%100 veya Designer) parça da ölçeklenmez
        float katsayi = sahip.DeviceDpi / 96F;
        parca.Scale(new SizeF(katsayi, katsayi));
    }

    // Kontrolün içindeki tüm kontroller (iç içe olanlar dahil).
    private static IEnumerable<Control> Altindakiler(Control kontrol)
    {
        foreach (Control c in kontrol.Controls)
        {
            yield return c;
            foreach (var alt in Altindakiler(c)) yield return alt;
        }
    }

    // %100'e göre yazılmış bir pikseli o anki ölçeğe çevirir (ör. 34 → %150'de 51).
    public static int Px(Control kontrol, int deger) => (int)Math.Round(deger * kontrol.DeviceDpi / 96F);
}
