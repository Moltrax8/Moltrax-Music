using System.Reflection;

namespace MoltraxMusic;

internal class MusicWindow : Form
{
    internal static Icon RecordIcon(int size)
    {
        using var source=typeof(MusicWindow).Assembly.GetManifestResourceStream("music.ico")!;
        using var icon=new Icon(source,size,size);
        return (Icon)icon.Clone();
    }
    protected readonly FlowLayoutPanel Body;
    private readonly int span;
    private static readonly bool Contrast=SystemInformation.HighContrast;
    protected static readonly Color Paper=Contrast?SystemColors.Window:Color.FromArgb(248,246,240);
    protected static readonly Color Ink=Contrast?SystemColors.WindowText:Color.FromArgb(18,31,54);
    private static readonly Color Detail=Contrast?Ink:Color.FromArgb(65,79,98);
    private static readonly Color Accent=Contrast?SystemColors.Highlight:Color.FromArgb(20,48,74);
    private readonly Font headline,emphasis;

    internal MusicWindow()
    {
        Text="Moltrax Music";
        Icon=RecordIcon(Px(32));
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(DeviceDpi,DeviceDpi);
        MaximizeBox=false;
        MinimizeBox=true;
        Font=new Font("Segoe UI",10f);
        headline=new Font(Font.FontFamily,18f,FontStyle.Bold);
        emphasis=new Font(Font.FontFamily,10f,FontStyle.Bold);
        BackColor=Paper;
        ForeColor=Ink;
        AutoSize=false;
        int pad=Px(24);
        int width=Math.Min(Px(500),Screen.FromPoint(Cursor.Position).WorkingArea.Width-Px(40));
        span=width-2*pad-Px(24);
        Body=new FlowLayoutPanel {
            AutoSize=false, FlowDirection=FlowDirection.TopDown, WrapContents=false, AutoScroll=true,
            Dock=DockStyle.Fill, Padding=new Padding(pad,pad,Px(6),pad), Margin=Padding.Empty
        };
        Controls.Add(Body);
        ClientSize=new Size(width,Px(500));
    }

    protected int Px(int logical)=>LogicalToDeviceUnits(logical);
    protected void Heading(string title, string step)
    {
        AcceptButton=CancelButton=null;
        foreach(var control in Body.Controls.Cast<Control>().ToArray())control.Dispose();
        var top=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=Padding.Empty};
        var mark=new PictureBox{Width=Px(32),Height=Px(32),SizeMode=PictureBoxSizeMode.Zoom,Image=Icon?.ToBitmap(),
            Margin=new Padding(0,0,Px(10),0)};
        mark.Disposed+=(_,_)=>mark.Image?.Dispose();
        top.Controls.Add(mark);
        top.Controls.Add(new Label{Text="Moltrax Music     /     "+step,AutoSize=true,Font=emphasis,ForeColor=Detail,Margin=new Padding(0,Px(8),0,0)});
        Body.Controls.Add(top);
        Caption(title,headline,Ink,16);
    }

    protected Label Caption(string text,Font? font=null,Color? color=null,int gap=7)
    {
        var label=new Label {Text=text,Font=font??Font,AutoSize=true,UseMnemonic=false,ForeColor=color??Detail,
            MaximumSize=new Size(span,0),Margin=new Padding(0,Px(gap),0,Px(2))};
        Body.Controls.Add(label);
        return label;
    }
    protected TextBox Field(string label,string hint,string value="",bool readOnly=false)
    {
        Caption(label,emphasis,Ink,16);
        var box=new TextBox {Width=span,PlaceholderText=hint,Text=value,ReadOnly=readOnly,
            AccessibleName=label,Margin=new Padding(0,Px(5),0,Px(5)),MaxLength=2048};
        Body.Controls.Add(box);
        return box;
    }
    protected Button ActionButton(string label, bool primary=false)
    {
        var button=new Button{Text=label, AutoSize=true,MinimumSize=new Size(Px(130),Px(38)),
            UseVisualStyleBackColor=false, FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand,
            BackColor=primary?Accent:Paper,ForeColor=primary?(Contrast?SystemColors.HighlightText:Color.White):Ink,
            Font=emphasis,Margin=new Padding(0,Px(13),0,0),Padding=new Padding(Px(10),Px(2),Px(10),Px(2))};
        button.FlatAppearance.BorderColor=Contrast?Ink:primary?Accent:Color.FromArgb(165,174,181);
        button.FlatAppearance.MouseOverBackColor=Contrast?SystemColors.Highlight:
            primary?Color.FromArgb(36,74,99):Color.FromArgb(237,231,219);
        if(primary && !Contrast)button.EnabledChanged+=(_,_)=>{
            button.BackColor=button.Enabled?Accent:Color.FromArgb(225,228,231);
            button.FlatAppearance.BorderColor=button.Enabled?Accent:Color.FromArgb(201,205,208);
        };
        Body.Controls.Add(button);
        if(primary)AcceptButton=button;
        return button;
    }
    protected void Fit()
    {
        Body.PerformLayout();
        var area=Screen.FromControl(this).WorkingArea;
        var h=Math.Min(Body.GetPreferredSize(new Size(ClientSize.Width,0)).Height+Px(16),area.Height-Px(82));
        ClientSize=new Size(ClientSize.Width,Math.Max(Px(260),h));
        if(Visible)CenterToScreen();
    }
    protected static void Copy(Button button,string text)
    {
        try{Clipboard.SetText(text);button.Text="Copied";}
        catch(System.Runtime.InteropServices.ExternalException){
            MessageBox.Show("The clipboard is busy. Try again or select the code and press Ctrl+C.","Moltrax Music");
        }
    }

    protected string? SaveKit(Draft draft)
    {
        using var dialog=new FolderBrowserDialog{Description="Choose where to save a new receiver folder.",UseDescriptionForTitle=true};
        if(dialog.ShowDialog(this)!=DialogResult.OK)return null;
        using var assets=Assembly.GetExecutingAssembly().GetManifestResourceStream("kit.json")!;
        return draft.Export(dialog.SelectedPath,assets);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){headline.Dispose();emphasis.Dispose();}
        base.Dispose(disposing);
    }
}

internal sealed class SetupForm : MusicWindow
{
    internal Pairing? Connected {get;private set;}
    public SetupForm(Draft? pending)
    {
        if(pending is null)Start();
        else Finish(pending);
    }

    private void Start(Draft? previous=null)
    {
        Heading("Put Spotify on your site","1 of 2");
        Caption("Your Windows tray app sends song details to a small receiver in your own Cloudflare account.");
        var site=Field("Your website address","https://example.org",previous?.Site??"");
        var preview=Caption("Use the address visitors see. Only the website origin is saved.");
        Caption("You’ll need Node.js 24 LTS and a Cloudflare account for setup. No Spotify developer account is needed.",gap:13);
        var save=ActionButton("Save receiver folder…",true);
        Caption("Choose a folder you can find again. Nothing is published yet.");
        var cancel=ActionButton("Not now");
        cancel.DialogResult=DialogResult.Cancel;
        CancelButton=cancel;
        void RefreshUrl(){
            var origin=Draft.Origin(site.Text);
            save.Enabled=origin!=null;
            preview.Text=origin!=null?"Connect to "+origin:"Enter a full HTTPS website address.";
        }
        site.TextChanged+=(_,_)=>RefreshUrl();
        RefreshUrl();
        save.Click+=(_,_)=>{
            var origin=Draft.Origin(site.Text);
            if(origin is null)return;
            var draft=previous?.Site==origin?previous:Draft.Create(origin);
            try{
                var path=SaveKit(draft);
                if(path is null)return;
                draft.Remember();
                Finish(draft,path);
            }
            catch(Exception ex)when(Settings.StorageError(ex)){
                MessageBox.Show(this,"Couldn’t save the setup files. Choose another writable folder and try again.",Text);
            }
        };
        ActiveControl=site;
        site.Select(site.TextLength,0);
        Fit();
    }

    private void Finish(Draft draft,string? folder=null)
    {
        Heading("Connect your receiver","2 of 2");
        Caption("Run Setup.cmd in your receiver folder. Approve Cloudflare in a browser you open yourself, then paste the resulting address below.");
        if(folder!=null)Field("Receiver folder","",folder,true);
        var address=Field("Cloudflare receiver address","https://"+draft.Worker+".…workers.dev");
        var status=Caption("Use the workers.dev URL for "+draft.Worker+".");
        Caption("Share on "+draft.Site,null,Ink,15);
        Caption("Anyone can see and save the title, artist, cover, progress and five recent tracks. Spotify can report private sessions, ads and podcasts too. No audio or phone activity is sent.");
        var approve=new CheckBox{Text="I want to share this listening activity publicly.",AutoSize=true,MaximumSize=new Size(address.Width,0),
            Margin=new Padding(0,Px(10),0,0),AccessibleName="Allow public listening activity"};
        Body.Controls.Add(approve);
        var connect=ActionButton("Connect and share",true);
        var back=ActionButton("Back to website and files");
        connect.Enabled=false;
        void Check(){
            bool ok=draft.Receiver(address.Text)!=null;
            status.Text=ok?"Address matches. Review what you’re sharing.":"Use the workers.dev URL for "+draft.Worker+".";
            connect.Enabled=ok && approve.Checked;
        }
        address.TextChanged+=(_,_)=>Check();
        approve.CheckedChanged+=(_,_)=>Check();
        back.Click+=(_,_)=>Start(draft);
        connect.Click+=async (_,_)=>{
            var endpoint=draft.Receiver(address.Text);
            if(endpoint is null||!approve.Checked)return;
            var device=new Pairing(endpoint,draft.Key,draft.Site,draft.Worker);
            Body.Enabled=false;
            connect.Text="Checking receiver…";
            try{
                using var receiver=new Receiver(device);
                await receiver.ValidateAsync();
                if(IsDisposed||!Visible)return;
                device.Save();
                Connected=device;
                DialogResult=DialogResult.OK;
            }
            catch(Exception ex)when(ex is HttpRequestException or TaskCanceledException || Settings.StorageError(ex)){
                if(IsDisposed||!Visible)return;
                string message=Settings.StorageError(ex)?"Couldn’t protect the saved connection on this PC. Check the Windows account’s storage.":
                    ex is HttpRequestException {StatusCode:System.Net.HttpStatusCode.Unauthorized}?
                    "The receiver rejected this device. Export and deploy a new folder from this app.":
                    "The receiver didn’t confirm this website. Check the address and Setup.cmd output, then retry.";
                MessageBox.Show(this,message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            finally{
                if(!IsDisposed){Body.Enabled=true;connect.Text="Connect and share";}
            }
        };
        ActiveControl=address;
        Fit();
    }
}

internal sealed class EmbedForm : MusicWindow
{
    private readonly Label statusLine;
    public void Report(string status,string site)=>statusLine.Text=status+"   ·   "+site;
    public EmbedForm(Pairing device,string status)
    {
        Heading("Add the music panel","Website");
        statusLine=Caption(status+"   ·   "+device.Site);
        Caption("Paste this line once before the closing </body> tag on your website. Publish the page and start a song in Spotify for Windows.",gap:15);
        var code=Field("Website code","",device.Embed,true);
        code.Multiline=true;
        code.WordWrap=true;
        code.Height=Px(76);
        var copy=ActionButton("Copy website code",true);
        ActiveControl=copy;
        copy.Click+=(_,_)=>Copy(copy,device.Embed);
        Caption("The panel stays hidden until the first track arrives. Drag it on desktop or mobile. Visitors can’t change your playback.",gap:16);
        Caption("Right-click the record by the Windows clock to pause or clear your feed. Open the app again after signing in to Windows.");
        var close=ActionButton("Close");
        close.Click+=(_,_)=>Close();
        CancelButton=close;
        Fit();
    }
}
