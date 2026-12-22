using DevExpress.XtraBars.Navigation;

namespace BayiAI.UI.Altyapi;

// Sol menünün sağ kenarındaki ince tutamak: Fareyle tutup sürükleyince menü genişler veya daralır.
//   - Çok daraltılırsa menü sadece ikonlara iner; sağa çekilince yeniden açılır.
//   - Çift tıklayınca ilk genişliğine döner.
//   - Seçilen genişlik bu bilgisayarda saklanır, program sonraki açılışta aynı genişlikle başlar.
public class MenuTutamaci : Control
{
    // Ölçüler %100 ekran ölçeğine göredir (Olcekleme.Px ile büyütülür).
    private const int Varsayilan = 250, EnDar = 190, EnGenis = 320, IkonaInmeSiniri = 130;

    private static readonly string AyarDosyasi =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BayiAI", "menu-genisligi.txt");

    private readonly AccordionControl _menu;
    private readonly ToolTip _ipucu = new();
    private int? _tutulanX;   // Sürükleme sırasında farenin tutamak içindeki ilk yeri (null: sürüklenmiyor)
    private bool _uzerinde;

    public MenuTutamaci(AccordionControl menu)
    {
        _menu = menu;
        Dock = DockStyle.Left;
        Cursor = Cursors.VSplit;
        TabStop = false;
        BackColor = Tema.MenuZemin;
        SetStyle(ControlStyles.Selectable, false);
        _ipucu.SetToolTip(this, "Menüyü genişletmek veya daraltmak için sürükleyin. Çift tıklayınca ilk hâline döner.");
    }

    private bool IkonModunda => _menu.OptionsMinimizing.State == AccordionControlState.Minimized;

    // Ekran ölçeği belli olduktan sonra (form yüklenirken) çağrılır: Kendi kalınlığını ve kayıtlı genişliği uygular.
    public void Hazirla()
    {
        Width = Olcekleme.Px(this, 6);
        GenislikVer(KayitliGenislik());
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && e.Clicks == 1) _tutulanX = e.X;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_tutulanX is not int x) return;

        int istenen = _menu.Width + e.X - x;   // Farenin gösterdiği genişlik
        if (istenen < Olcekleme.Px(this, IkonaInmeSiniri))
        {
            if (!IkonModunda) _menu.OptionsMinimizing.State = AccordionControlState.Minimized;
            return;
        }
        GenislikVer((int)Math.Round(istenen * 96F / DeviceDpi));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_tutulanX is null) return;
        _tutulanX = null;
        Kaydet();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        _tutulanX = null;
        GenislikVer(Varsayilan);
        Kaydet();
    }

    // Fare üzerindeyken mavi görünür: Nereden tutulacağı anlaşılsın.
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _uzerinde = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _uzerinde = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e) =>
        e.Graphics.Clear(_uzerinde || _tutulanX != null ? Tema.Vurgu : Tema.MenuZemin);

    // genislik: %100 ölçeğe göre.
    private void GenislikVer(int genislik)
    {
        genislik = Math.Clamp(genislik, EnDar, EnGenis);
        int px = Olcekleme.Px(this, genislik);
        // ≡ düğmesiyle açılınca da bu genişliğe dönsün. DevExpress bu değeri ekran ölçeğiyle kendisi çarpar, o yüzden px verilmez.
        _menu.OptionsMinimizing.NormalWidth = genislik;
        if (IkonModunda) _menu.OptionsMinimizing.State = AccordionControlState.Normal;
        if (_menu.Width != px) _menu.Width = px;
    }

    private static int KayitliGenislik()
    {
        try { return int.TryParse(File.ReadAllText(AyarDosyasi), out int g) ? g : Varsayilan; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Varsayilan; }   // İlk açılışta dosya yoktur
    }

    private void Kaydet()
    {
        if (IkonModunda) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AyarDosyasi)!);
            File.WriteAllText(AyarDosyasi, ((int)Math.Round(_menu.Width * 96F / DeviceDpi)).ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Genişlik saklanamazsa program çalışmaya devam eder, sonraki açılışta varsayılan kullanılır.
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ipucu.Dispose();
        base.Dispose(disposing);
    }
}
