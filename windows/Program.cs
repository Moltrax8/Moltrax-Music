using Microsoft.Win32;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace MoltraxMusic;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        using var instance = new Mutex(true, @"Local\MoltraxMusic.Desktop.v1", out var first);
        ApplicationConfiguration.Initialize();
        if (!first)
        {
            MessageBox.Show("Moltrax Music is already open. Look for the record in the notification area or finish setup in the other window.", "Moltrax Music");
            return;
        }
        var pairing=Settings.Load();
        var firstRun=pairing is null;
        if (pairing is null)
        {
            using var setup=new SetupForm(Settings.Resume());
            if (setup.ShowDialog()!=DialogResult.OK) return;
            pairing=setup.Connected;
        }
        if (pairing is null) return;
        using var tray = new MusicTray(pairing);
        if(firstRun)tray.ShowCode();
        Application.Run(tray);
    }
}

internal sealed class MusicTray : ApplicationContext
{
    private readonly SynchronizationContext ui = new WindowsFormsSynchronizationContext();
    private readonly NotifyIcon icon = new() { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application };
    private readonly ToolStripMenuItem toggle = new("Pause sharing");
    private readonly System.Windows.Forms.Timer timer = new();
    private readonly Receiver receiver;
    private readonly Pairing device;
    private EmbedForm? code;
    private string currentStatus="Connecting";
    private readonly List<Session> sessions = [];
    private Manager? manager;
    private Song? last;
    private bool paused, sleeping, closing, busy, pending, dirty, forget, clearHistory;
    private bool rescan = true;
    private int retrySeconds = 5;
    private long nextRefresh, lastSent, nextTimeline, nextPicture;

    public MusicTray(Pairing pairing)
    {
        device = pairing;
        receiver = new Receiver(pairing);
        var menu = new ContextMenuStrip();
        paused = pairing.Paused;
        toggle.Text = paused ? "Resume sharing" : "Pause sharing";
        menu.Items.Add("Website code and instructions…",null,(_,_)=>ShowCode());
        menu.Items.Add("Copy public feed URL",null,(_,_)=>{
            try { Clipboard.SetText(device.Feed); }
            catch(System.Runtime.InteropServices.ExternalException){
                MessageBox.Show("The clipboard is busy. Try again.","Moltrax Music");
            }
        });
        menu.Items.Add("Export receiver folder…",null,(_,_)=>{
            using var dialog=new FolderBrowserDialog {Description="Choose a folder for a fresh copy of the receiver.",UseDescriptionForTitle=true};
            if(dialog.ShowDialog()!=DialogResult.OK)return;
            try{
                using var assets=typeof(Program).Assembly.GetManifestResourceStream("kit.json")!;
                var dest=device.Draft.Export(dialog.SelectedPath,assets);
                MessageBox.Show("Run Setup.cmd inside this folder to update your receiver.\n\n"+dest,"Moltrax Music");
            }
            catch(Exception ex)when(Settings.StorageError(ex)){
                MessageBox.Show("Couldn’t save the receiver folder. Check the selected location.","Moltrax Music");
            }
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(toggle);
        void SetPaused(bool value)
        {
            try { (pairing with { Paused = value }).Save(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
            {
                MessageBox.Show("Couldn’t save the sharing preference. The change will only apply until exit.", "Moltrax Music");
            }
            code?.Close();
            paused = value;
            toggle.Text = paused ? "Resume sharing" : "Pause sharing";
            Wake();
        }
        toggle.Click += (_, _) => SetPaused(!paused);
        menu.Items.Add("Clear shared songs and pause", null, (_, _) =>
        {
            if (MessageBox.Show("Clear the current song and recent list from the feed?", "Moltrax Music",
                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            clearHistory = true;
            SetPaused(true);
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Disconnect this device", null, (_, _) =>
        {
            if (MessageBox.Show("Forget this PC and exit? Recent tracks remain public. Use Clear shared songs and pause first to remove them.", "Moltrax Music",
                MessageBoxButtons.YesNo) == DialogResult.Yes) Close(true);
        });
        menu.Items.Add("Exit", null, (_, _) => Close(false));
        icon.ContextMenuStrip = menu;
        Status("Connecting");
        icon.Visible = true;
        icon.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)ShowCode();};
        SystemEvents.PowerModeChanged += Power;
        timer.Tick += async (_, _) => await UpdateAsync();
        Wake();
    }

    private void Status(string text)
    {
        currentStatus=text;
        icon.Text = "Moltrax Music · " + text;
        if(code is {IsDisposed:false})code.Report(text,device.Site);
    }

    internal void ShowCode()
    {
        if(closing)return;
        if(code is null||code.IsDisposed)
        {
            code=new EmbedForm(device,paused?"Sharing paused":currentStatus);
            code.Show();
        }
        else
        {
            code.WindowState=FormWindowState.Normal;
            code.Activate();
        }
    }

    private void Close(bool removeKey)
    {
        forget = removeKey;
        closing = true;
        icon.ContextMenuStrip!.Enabled = false;
        Wake();
    }

    // Coalesce metadata/playback events. Only one read or write can be in flight.
    private void Wake(int delay = 150)
    {
        if (busy)
        {
            pending = true;
            return;
        }
        if (timer.Enabled && timer.Interval <= delay) return;
        timer.Stop();
        timer.Interval = delay;
        timer.Start();
    }

    private void Power(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.StatusChange) return;
        ui.Post(_ =>
        {
            sleeping = e.Mode == PowerModes.Suspend;
            rescan = true;
            Wake();
        }, null);
    }

    private void SessionsChanged(Manager sender, SessionsChangedEventArgs args) =>
        ui.Post(_ => { rescan = true; if (!paused && !sleeping) Wake(); }, null);
    private void Changed(Session sender, object args) =>
        ui.Post(_ => { if (!paused && !sleeping) Wake(); }, null);

    private void Timeline(Session sender, TimelinePropertiesChangedEventArgs args) =>
        ui.Post(_ =>
        {
            if (paused || sleeping || closing || Environment.TickCount64 < nextTimeline) return;
            // Some media sessions emit a timeline event every second.
            nextTimeline = Environment.TickCount64 + 4_000;
            Wake(420);
        }, null);

    private void Detach()
    {
        foreach (var session in sessions)
        {
            try
            {
                session.MediaPropertiesChanged -= Changed;
                session.PlaybackInfoChanged -= Changed;
                session.TimelinePropertiesChanged -= Timeline;
            }
            catch (System.Runtime.InteropServices.COMException) { /* session already gone */ }
        }
        sessions.Clear();
    }

    internal static bool IsSpotify(string id) => Sources.IsSpotify(id);

    private static bool Playing(Session s) => s.GetPlaybackInfo()?.PlaybackStatus ==
        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    private async Task<Song?> ReadAsync()
    {
        if (manager is null)
        {
            var next = await Manager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            if (next is null) throw new InvalidOperationException("No media session manager");
            next.SessionsChanged += SessionsChanged;
            manager = next;
            rescan = true;
        }
        if (rescan)
        {
            Detach();
            foreach (var s in manager.GetSessions().Where(s => IsSpotify(s.SourceAppUserModelId)))
            {
                sessions.Add(s);
                s.MediaPropertiesChanged += Changed;
                s.PlaybackInfoChanged += Changed;
                s.TimelinePropertiesChanged += Timeline;
            }
            rescan = false;
        }
        var active = sessions.FirstOrDefault(Playing);
        if (active is null) return null;
        var info = await active.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        if (!Playing(active) || string.IsNullOrWhiteSpace(info?.Title)
                             || string.IsNullOrWhiteSpace(info.Artist)) return null;
        var song = Song.From(info.Title, info.Artist);
        if (song is null) return null;
        var artwork = song.SameTrack(last) ? last?.Artwork : null;
        // A missing thumbnail must not prevent text delivery. Avoid decoding on every timeline event.
        if (artwork is null && (last is null || !song.SameTrack(last) || Environment.TickCount64>=nextPicture))
        {
            artwork=await Artwork.ReadAsync(info.Thumbnail);
            nextPicture=Environment.TickCount64+5_000;
        }
        if (!Playing(active) || paused || sleeping || closing) return null;
        song = song with { Artwork = artwork };
        try
        {
            var time = active.GetTimelineProperties();
            if (time is not null)
                song = song.WithTimeline(time.Position - time.StartTime, time.EndTime - time.StartTime,
                    DateTimeOffset.UtcNow - time.LastUpdatedTime);
        }
        catch (System.Runtime.InteropServices.COMException) { /* Optional session data. */ }
        return song;
    }

    private async Task UpdateAsync()
    {
        timer.Stop();
        if (busy) return;
        busy = true;
        pending = false;
        int next = 0;
        bool exiting = closing;
        try
        {
            var clearing = clearHistory;
            var song = closing || paused || sleeping || clearing ? null : await ReadAsync();
            if (pending && !exiting) return; // a newer event arrived while reading
            var measuredAt = Environment.TickCount64;
            if (clearing || dirty || (song?.NeedsUpdate(last, measuredAt - lastSent) ?? last is not null))
            {
                dirty = true;
                await receiver.SendAsync(song,clearing);
                if (clearing)
                {
                    clearHistory = false;
                    icon.ShowBalloonTip(2500, "Moltrax Music", "Shared songs cleared.", ToolTipIcon.Info);
                    if (!paused) pending = true;
                }
                dirty = false;
                last = song;
                lastSent = measuredAt;
                nextRefresh = lastSent + 45_000;
            }
            retrySeconds = 5;
            Status(paused ? "Sharing paused" : song is null ? "Waiting for Spotify" : "Sharing Spotify");
            if (song is not null)
            {
                var retryPicture=song.Artwork is null && measuredAt-lastSent<10_000;
                var nextRead=retryPicture?Math.Min(nextPicture,nextRefresh):nextRefresh;
                next=(int)Math.Clamp(nextRead-Environment.TickCount64,1,45_000);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TimeoutException or TaskCanceledException
                                    or System.Runtime.InteropServices.COMException or InvalidOperationException
                                    or UnauthorizedAccessException or IOException)
        {
            if (ex is not (HttpRequestException or TaskCanceledException))
            {
                if (manager is not null)
                {
                    try { manager.SessionsChanged -= SessionsChanged; }
                    catch (System.Runtime.InteropServices.COMException) { }
                }
                manager = null;
                rescan = true;
            }
            Status(clearHistory ? "Clear pending · retrying" : "Connection interrupted · retrying");
            if (exiting && clearHistory) MessageBox.Show("Couldn’t clear the shared songs. Check your connection.", "Moltrax Music");
            next = retrySeconds * 1000;
            retrySeconds = Math.Min(retrySeconds * 2, 60);
        }
        finally
        {
            busy = false;
            if (exiting)
            {
                if (forget)
                {
                    try { Settings.Forget(); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        MessageBox.Show("Couldn’t remove the saved connection. Remove connection.bin and setup.bin in %LocalAppData%\\MoltraxMusicDesktop.", "Moltrax Music");
                    }
                }
                ExitThread();
            }
            else if (pending) Wake();
            else if (next > 0) Wake(next);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= Power;
            timer.Dispose();
            Detach();
            if (manager is not null)
            {
                try { manager.SessionsChanged -= SessionsChanged; }
                catch (System.Runtime.InteropServices.COMException) { }
            }
            code?.Dispose();
            icon.Visible = false;
            icon.ContextMenuStrip?.Dispose();
            icon.Dispose();
            receiver.Dispose();
        }
        base.Dispose(disposing);
    }
}
