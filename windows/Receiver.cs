using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;

namespace MoltraxMusic;

internal sealed record Song(string Title, string Artist)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Artwork { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PositionMs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DurationMs { get; init; }

    public bool SameTrack(Song? other) => other is not null && Title == other.Title && Artist == other.Artist;

    public Song WithTimeline(TimeSpan position, TimeSpan duration, TimeSpan age)
    {
        var size = (long)duration.TotalMilliseconds;
        var offset = (long)position.TotalMilliseconds;
        if (size is < 1000 or > 86400000 || offset < 0 || offset > size) return this;
        // Position is measured at LastUpdatedTime. Discard implausible clocks.
        var since = (long)age.TotalMilliseconds;
        if (since < -5000 || since > size + 5000) return this;
        return this with { DurationMs = (int)size, PositionMs = (int)Math.Min(size, offset + Math.Max(0, since)) };
    }

    public bool NeedsUpdate(Song? previousSong, long since)
    {
        if (previousSong is null || !SameTrack(previousSong) || DurationMs != previousSong.DurationMs ||
            Artwork != previousSong.Artwork || since >= 45_000) return true;
        if (PositionMs is not int position || previousSong.PositionMs is not int before) return false;
        return Math.Abs(position - Math.Min((long)(DurationMs ?? int.MaxValue), before + since)) > 2500;
    }

    public static Song? From(string? title, string? artist)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
        static string Trim(string input)
        {
            var value = input.Trim().Normalize(NormalizationForm.FormC);
            if (value.Length <= 200) return value;
            return value[..(char.IsHighSurrogate(value[199]) ? 199 : 200)].TrimEnd();
        }
        return new(Trim(title),Trim(artist));
    }
}

internal sealed class Receiver : IDisposable
{
    private readonly HttpClient http;
    private readonly Pairing device;
    private long previous;

    public Receiver(Pairing pairing, HttpMessageHandler? transport = null)
    {
        if (!pairing.Valid) throw new ArgumentException("Unexpected music receiver");
        device=pairing;
        http = new HttpClient(transport ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = pairing.Endpoint, Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 4096
        };
    }

    private async Task PostAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method,path) { Content = content };
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",device.Key);
        using var response = await http.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.NoContent)
            throw new HttpRequestException("No acknowledgement from the music receiver",null,response.StatusCode);
    }

    public async Task ValidateAsync()
    {
        // Check the public endpoint and its website before sending any credential.
        using var request=new HttpRequestMessage(HttpMethod.Get,"music");
        request.Headers.Add("Origin",device.Site);
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead);
        if (response.StatusCode!=HttpStatusCode.OK ||
            !response.Headers.TryGetValues("Access-Control-Allow-Origin",out var origins) ||
            !origins.SequenceEqual([device.Site]))
            throw new HttpRequestException("Check the receiver address and website.",null,response.StatusCode);
        await PostAsync(HttpMethod.Post,"pair");
    }

    public Task SendAsync(Song? song, bool clear = false)
    {
        long sentAt = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),previous+1);
        previous = sentAt;
        return PostAsync(clear ? HttpMethod.Delete : HttpMethod.Put, "playback",JsonContent.Create(new {song,sentAt}));
    }

    public void Dispose() => http.Dispose();
}
