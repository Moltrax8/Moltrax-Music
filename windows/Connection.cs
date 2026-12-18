using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MoltraxMusic;

internal sealed record Pairing(Uri Endpoint, string Key, string Site, string Worker, bool Paused = false)
{
    public override string ToString() => "Music receiver connection";
    internal string Embed => $"<script type=\"module\" src=\"{Endpoint}embed.js\"></script>";
    internal string Feed => new Uri(Endpoint, "music").AbsoluteUri;
    internal Draft Draft => new(Site,Worker,Key);
    internal bool Valid => Draft.Valid && Draft.Receiver(Endpoint.AbsoluteUri) == Endpoint;
}

internal sealed record Draft(string Site, string Worker, string Key)
{
    public override string ToString() => "Music receiver setup";
    internal const string Prefix = "moltrax-music-";
    internal static Draft Create(string site) => new(site, Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6)),
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));

    internal bool Valid => Key is { Length: 64 } && Key.All(Uri.IsHexDigit)
        && Worker is not null && Worker.Length == Prefix.Length+12 && Worker.StartsWith(Prefix, StringComparison.Ordinal)
        && Worker[Prefix.Length..].All(Uri.IsHexDigit) && Site is not null && Origin(Site) == Site;

    internal static string? Origin(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length>2048 || text.Any(char.IsControl) || text.Contains('\\')) return null;
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length!=0 ||
            url.HostNameType!=UriHostNameType.Dns || !url.Host.Contains('.') || url.Host.EndsWith('.')) return null;
        var host = url.IdnHost.ToLowerInvariant();
        if (host.Split('.').Any(part=>part.Length is 0 or >63 || part.StartsWith('-') || part.EndsWith('-') ||
            !part.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'))) return null;
        return "https://"+host;
    }

    internal Uri? Receiver(string? text)
    {
        var origin=Origin(text);
        if (origin is null || !Uri.TryCreate(text!.Trim(),UriKind.Absolute,out var url) ||
            url.Query.Length!=0 || url.Fragment.Length!=0 || url.AbsolutePath!="/")return null;
        string[] parts=url.IdnHost.Split('.');
        if (parts.Length!=4 || !parts[0].Equals(Worker,StringComparison.OrdinalIgnoreCase) ||
            !origin.EndsWith(".workers.dev",StringComparison.Ordinal)) return null;
        return new Uri(origin+"/");
    }

    internal string Export(string parent, Stream kit)
    {
        if (!Valid) throw new InvalidDataException("Invalid connection");
        var files = JsonSerializer.Deserialize<Dictionary<string,string>>(kit) ?? throw new InvalidDataException();
        var config = JsonNode.Parse(files["receiver/wrangler.jsonc"])!.AsObject();
        config["name"]=Worker;
        config["vars"]=new JsonObject {
            ["SITE_ORIGIN"]=Site,
            ["MUSIC_KEY_SHA256"]=Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(Key)))
        };
        files["receiver/wrangler.local.json"]=config.ToJsonString(new(){WriteIndented=true});
        files["READ ME.txt"]="Moltrax Music\r\n\r\nWebsite: "+Site+"\r\nReceiver: "+Worker+
          "\r\n\r\nRun Setup.cmd with Node.js 24 LTS installed. Read each prompt. Copy the resulting workers.dev URL into the app."+
          "\r\nThis folder contains your site settings and a public device fingerprint. Keep it out of source control.\r\n";
        string dest=Path.Combine(parent,"Music receiver "+Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4)));
        if(Directory.Exists(dest))throw new IOException("Destination exists");
        Directory.CreateDirectory(dest);
        foreach(var (name,value) in files)
        {
            if (name.Contains('\\') || name.Contains(':') || name.Split('/').Any(p=>p is "." or ".." or ""))
                throw new InvalidDataException("Unexpected filename");
            var file=Path.Combine(dest,name.Replace('/',Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            using var writer=new StreamWriter(output,new UTF8Encoding(false));
            writer.Write(value);
        }
        return dest;
    }
}
