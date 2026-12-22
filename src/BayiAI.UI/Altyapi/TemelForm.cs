using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Altyapi;

// Tüm formlarımızın atası (miras: GirisForm : TemelForm).
// Görevi: Her formun kendi "kapsamı" (scope) olsun. Formun tüm servisleri aynı veritabanı bağlantısını kullanır,
// form kapanınca bağlantı da kapanır.
public class TemelForm : XtraForm
{
    private IServiceScope? _kapsam;

    // EKRAN ÖLÇEĞİ (DPI): Kodla kurulan pencerelerde ölçüler %100 ekrana göre yazılır.
    // Pencere açılırken bunları gerçek ekran ölçeğine (%125, %150...) göre büyütüyoruz; yazılar kutulara sığar.
    // Designer'la yapılan pencereler Windows tarafından zaten ölçekleniyor, onlara dokunulmaz.
    protected override void OnLoad(EventArgs e)
    {
        if (Olcekleme.KodlaKurulanaUygula(this))
        {
            // Büyüyen pencereyi tekrar ortala.
            if (StartPosition == FormStartPosition.CenterParent && Owner != null) CenterToParent();
            else if (StartPosition is FormStartPosition.CenterScreen or FormStartPosition.CenterParent) CenterToScreen();
        }
        base.OnLoad(e);
        // Düğme renkleri ve tablo stili (Designer pencereleri dahil).
        if (!DesignMode) Gorunum.Guzellestir(this);
    }

    // Programın simgesi (.exe'ye gömülü BayiAI.ico): Pencere başlığında ve görev çubuğunda görünür.
    private static readonly Icon? _simge = Environment.ProcessPath is string yol ? Icon.ExtractAssociatedIcon(yol) : null;

    public TemelForm()
    {
        if (_simge != null) IconOptions.Icon = _simge;
    }

    // Kullanımı: var giris = Servis<GirisServisi>();
    // Kapsam ilk istekte açılır (lazy). Visual Studio tasarım ekranında servis istenmediği için tasarımcı sorunsuz açılır.
    protected T Servis<T>() where T : notnull
    {
        _kapsam ??= Program.Servisler.CreateScope();
        return _kapsam.ServiceProvider.GetRequiredService<T>();
    }

    // Form kapanınca kapsamı (ve veritabanı bağlantısını) kapat.
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _kapsam?.Dispose();
        _kapsam = null;
        base.OnFormClosed(e);
    }

    // Ortak mesaj kutuları: Her formda aynı görünsün.
    protected void Hata(string mesaj) =>
        XtraMessageBox.Show(this, mesaj, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    protected void Bilgi(string mesaj) =>
        XtraMessageBox.Show(this, mesaj, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);

    protected bool Onayla(string soru) =>
        XtraMessageBox.Show(this, soru, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
