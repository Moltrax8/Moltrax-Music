using System.Net;
using System.Text.Json;
using System.Security.Cryptography;
using MoltraxMusic;

foreach (var player in new[]{"Spotify.exe","SPOTIFY.EXE",@"D:\Apps\Spotify.exe","SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"})
    if (!Sources.IsSpotify(player)) throw new InvalidOperationException("Spotify filter");
foreach (var player in new string?[]{null,"","browser.exe","music","OtherSpotify.exe","Spotify.exe.bak","SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Other"})
    if (Sources.IsSpotify(player)) throw new InvalidOperationException("unrelated media session");

var cue = new Song("test", "artist");
var position = cue.WithTimeline(TimeSpan.FromSeconds(3),TimeSpan.FromSeconds(122),TimeSpan.FromSeconds(7));
if (position.PositionMs != 10000 || position.DurationMs != 122000 ||
    cue.WithTimeline(TimeSpan.Zero,TimeSpan.Zero,TimeSpan.Zero) != cue ||
    cue.WithTimeline(TimeSpan.Zero,TimeSpan.FromMinutes(1),TimeSpan.FromHours(9)) != cue ||
    (position with { PositionMs = 12000 }).NeedsUpdate(position,2000) ||
    !(position with { PositionMs = 62000 }).NeedsUpdate(position,3000) ||
    !position.NeedsUpdate(position,45000) || !(position with { Artwork="x" }).NeedsUpdate(position,0))
    throw new InvalidOperationException("timeline rate or update");
var draft=Draft.Create("https://site.example");
var root="https://"+draft.Worker+".demo.workers.dev";
var device=new Pairing(new Uri(root),draft.Key,draft.Site,draft.Worker);
if(!device.Valid || draft.Receiver(root+"/")!=device.Endpoint || !device.Embed.Contains(root+"/embed.js") ||
    device.Feed!=root+"/music" || device.Embed.Contains(draft.Key) || device.ToString().Contains(draft.Key) ||
    Draft.Origin("https://SITE.example/test?path")!=draft.Site ||
    Draft.Origin("https://artist@site.example")!=null || Draft.Origin("http://example.org")!=null)
   throw new InvalidOperationException("connection settings");
foreach(var invalid in new[]{"https://wrong.demo.workers.dev",root+"?key=bad",root+"/music",root+".example",
    root+":123",root+"#link",root.Replace("https","http"),root.Replace("https://","https://user@")})
    if(draft.Receiver(invalid)!=null)throw new InvalidOperationException("invalid destination accepted");

using var kit=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("kit.json")!;
var dir=Directory.CreateTempSubdirectory("MusicTest-");
try
{
    var exported=draft.Export(dir.FullName,kit);
    var files=Directory.GetFiles(exported,"*",SearchOption.AllDirectories);
    if(files.Length<12 || !File.Exists(Path.Combine(exported,"Setup.cmd")) ||
      files.Any(f=>File.ReadAllText(f).Contains(draft.Key))) throw new InvalidOperationException("export");
    using var config=JsonDocument.Parse(File.ReadAllText(Path.Combine(exported,"receiver","wrangler.local.json")));
    var vars=config.RootElement.GetProperty("vars");
    if (vars.GetProperty("SITE_ORIGIN").GetString()!=draft.Site ||
       vars.GetProperty("MUSIC_KEY_SHA256").GetString()!=Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(draft.Key))))
       throw new InvalidOperationException("invalid vars");
    if(args.Length==1 && args[0]=="--export-fixture")
    {
        kit.Position=0;
        var fixture=draft.Export(Directory.GetCurrentDirectory(),kit);
        Console.WriteLine("Generated test kit: "+Path.GetFileName(fixture));
    }
}
finally{dir.Delete(true);}
var fake = new FakeReceiver(device.Key);
using var client = new Receiver(device,fake);
await client.ValidateAsync();
await client.SendAsync(Song.From(" Signal ", "Example"));
await client.SendAsync(null);
await client.SendAsync(null,true);
if (fake.Requests != 4 || Song.From("  ", "No") != null ||
    Song.From(new string('x',199)+"🎧","a")?.Title.Length != 199) throw new InvalidOperationException("song filtering");
fake.Status = HttpStatusCode.Redirect;
try { await client.ValidateAsync(); throw new InvalidOperationException("redirect"); }
catch(HttpRequestException) {}
try { using var invalid = new Receiver(device with {Endpoint = new Uri("http://music.invalid")}); throw new InvalidOperationException("http"); }
catch(ArgumentException) {}
if(fake.Requests!=4)throw new InvalidOperationException("sent credentials despite failed public check");
fake.Status=HttpStatusCode.OK;
fake.Origin="https://other.example";
try {await client.ValidateAsync();throw new InvalidOperationException("wrong origin");}catch(HttpRequestException){}
if(fake.Requests!=4)throw new InvalidOperationException("origin mismatch");
Console.WriteLine("Device setup, generated kit, redaction, public address, pairing, track, pause, clear and redirects passed.");

sealed class FakeReceiver(string key) : HttpMessageHandler
{
    public int Requests {get;private set;}
    public string Origin {get;set;}="https://site.example";
    public HttpStatusCode Status {get;set;}=HttpStatusCode.NoContent;
    private long newest;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        if (request.Method==HttpMethod.Get && request.RequestUri?.AbsolutePath=="/music")
        {
            if(request.Headers.Authorization!=null)throw new InvalidOperationException("unexpected authorization");
            var result=new HttpResponseMessage(Status==HttpStatusCode.NoContent?HttpStatusCode.OK:Status);
            result.Headers.Add("Access-Control-Allow-Origin",Origin);
            return result;
        }
        if(request.Headers.Authorization?.Scheme != "Bearer" || request.Headers.Authorization.Parameter != key)
            throw new InvalidOperationException("auth");
        Requests++;
        if(request.Method==HttpMethod.Post && request.RequestUri?.AbsolutePath=="/pair") return new(Status);
        if(request.RequestUri?.AbsolutePath!="/playback" || request.Method != (Requests==4?HttpMethod.Delete:HttpMethod.Put))
            throw new InvalidOperationException("path");
        using var data=JsonDocument.Parse(await request.Content!.ReadAsByteArrayAsync(ct));
        var root=data.RootElement;
        var current=root.GetProperty("song");
        var sent=root.GetProperty("sentAt").GetInt64();
        if(sent<=newest || root.EnumerateObject().Count()!=2) throw new InvalidOperationException("metadata");
        newest=sent;
        if(Requests==2 && (current.GetProperty("title").GetString()!="Signal" ||
            current.GetProperty("artist").GetString()!="Example" || current.EnumerateObject().Count()!=2))
            throw new InvalidOperationException("song");
        if(Requests>2 && current.ValueKind!=JsonValueKind.Null) throw new InvalidOperationException("stop");
        return new(Status);
    }
}
