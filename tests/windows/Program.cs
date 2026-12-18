using MoltraxMusic;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;

internal static class UiChecks
{
    static IEnumerable<Control> Children(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(child=>Children(child).Prepend(child));

    static void Require(bool value,string description)
    {
        if(!value)throw new InvalidOperationException(description);
    }

    static T Find<T>(Control form,string text) where T:Control =>
        Children(form).OfType<T>().Single(c=>c.Text==text);

    static void CheckWindow(Form form,string file)
    {
        Application.DoEvents();
        var frame=(FlowLayoutPanel)form.Controls[0];
        var bounds=frame.ClientSize;
        foreach(Control c in frame.Controls)
        {
            Require(c.Visible && c.Right <= bounds.Width && c.Left>=0,"Control clipped horizontally");
            if(c is Button || c is CheckBox)
                Require(c.Width>=48 && c.Height>=16,"Control too small");
        }
        Require(frame.Controls.Cast<Control>().Select(x=>x.Bounds).Zip(
            frame.Controls.Cast<Control>().Skip(1).Select(x=>x.Bounds)).All(p=>p.First.Bottom<=p.Second.Top),
            "Controls overlap");
        Directory.CreateDirectory("screens");
        using var screenshot=new Bitmap(form.ClientSize.Width,form.ClientSize.Height);
        frame.DrawToBitmap(screenshot,new Rectangle(Point.Empty,screenshot.Size));
        screenshot.Save(Path.Combine("screens",file+".png"),ImageFormat.Png);
        Console.WriteLine($"{file} {bounds.Width} x {bounds.Height} scroll {frame.VerticalScroll.Visible}");
    }

    [STAThread]
    static int Main()
    {
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true" ||
           Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")
            throw new InvalidOperationException("These checks require an isolated hosted Windows runner.");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoltraxMusicDesktop");
        Require(!Directory.Exists(dir),"Fresh account required");
        var key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var draft=new Draft("https://example.org","moltrax-music-012345abcdef",key);
        var address="https://"+draft.Worker+".example.workers.dev";
        var pair=new Pairing(new Uri(address),key,draft.Site,draft.Worker,true);
        using(var a=new SetupForm(null))
        {
            a.Show();
            var go=Find<Button>(a,"Save receiver folder…");
            var site=Children(a).OfType<TextBox>().Single();
            Require(!go.Enabled,"Empty address");
            site.Text="http://example.org";
            Require(!go.Enabled,"Plain HTTP");
            site.Text=draft.Site;
            Require(go.Enabled,"Valid address");
            CheckWindow(a,"setup");
            a.Close();
        }
        Require(!Directory.Exists(dir),"Closing setup must not save anything");
        var temporary = Directory.CreateTempSubdirectory("ReceiverKit-");
        using (var kit=typeof(SetupForm).Assembly.GetManifestResourceStream("kit.json")!)
        {
            var exported=draft.Export(temporary.FullName,kit);
            Require(File.Exists(Path.Combine(exported,"Setup.cmd")),"Setup script missing");
            Require(File.Exists(Path.Combine(exported,"receiver","widget.generated.mjs")),"Worker asset missing");
            Require(Directory.GetFiles(exported,"*",SearchOption.AllDirectories).All(f=>!File.ReadAllText(f).Contains(key)),"Key in kit");
            var local=Path.Combine(exported,"receiver","wrangler.local.json");
            Require(File.ReadAllText(local).Contains(draft.Site),"Site config");
            File.WriteAllText("out/fixture-path.txt",exported);
        }
        draft.Remember();
        Require(Settings.Resume()==draft && Settings.Load() is null,"Protected pending setup");
        using(var a=new SetupForm(Settings.Resume()))
        {
            a.Show();
            var field=Children(a).OfType<TextBox>().Single();
            var approve=Children(a).OfType<CheckBox>().Single();
            var connect=Find<Button>(a,"Connect and share");
            Require(!approve.Checked && !connect.Enabled,"Default consent");
            field.Text=address;
            Require(!connect.Enabled,"No implicit sharing");
            CheckWindow(a,"consent");
            approve.Checked=true;
            Require(connect.Enabled,"Deliberate opt-in");
            field.Text="https://unrelated.example";
            Require(!connect.Enabled,"Host mismatch");
            Find<Button>(a,"Back to website and files").PerformClick();
            Require(Children(a).OfType<TextBox>().Single().Text==draft.Site,"Back navigation");
            a.Close();
        }
        pair.Save();
        Require(Settings.Load()==pair && Settings.Resume() is null,"Connection persistence");
        var raw=File.ReadAllBytes(Path.Combine(dir,"connection.bin"));
        Require(!Encoding.UTF8.GetString(raw).Contains(key),"Protected settings");
        using(var code=new EmbedForm(pair,"Sharing paused"))
        {
            code.Show();
            Require(Children(code).OfType<TextBox>().Single().Text==pair.Embed &&
                Children(code).All(c=>!c.Text.Contains(key)),"Only public values in the embed dialog");
            CheckWindow(code,"embed");
            code.Close();
        }
        Settings.Forget();
        Require(Settings.Load() is null && Settings.Resume() is null,"Local disconnect");
        Console.WriteLine("Windows UI, consent, host, persistence and disconnect checks passed.");
        return 0;
    }
}
