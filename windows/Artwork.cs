using Windows.Storage.Streams;
using Windows.Graphics.Imaging;

namespace MoltraxMusic;

internal static class Artwork
{
    // Only decoded, scaled pixels are re-encoded. No source file, URI or image metadata is sent.
    public static async Task<string?> ReadAsync(IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null) return null;
        try
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var ct = cancel.Token;
            using var source = await thumbnail.OpenReadAsync().AsTask(ct);
            if (source.Size is 0 or > 8_388_608) return null;
            var decoder = await BitmapDecoder.CreateAsync(source).AsTask(ct);
            var width = decoder.PixelWidth;
            var height = decoder.PixelHeight;
            if (width is 0 or > 4096 || height is 0 or > 4096) return null;
            foreach (var edge in new[] { 192u, 128u })
            {
                var scale = Math.Min(1.0, (double)edge / Math.Max(width, height));
                var w = Math.Max(1u, (uint)(width * scale));
                var h = Math.Max(1u, (uint)(height * scale));
                var transform = new BitmapTransform { ScaledWidth = w, ScaledHeight = h,
                    InterpolationMode = BitmapInterpolationMode.Fant };
                var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
                    transform, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage).AsTask(ct);
                using var output = new InMemoryRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output).AsTask(ct);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, w, h, 96, 96, pixels.DetachPixelData());
                await encoder.FlushAsync().AsTask(ct);
                if (output.Size is 0 or > 32768) continue;
                using var reader = new DataReader(output.GetInputStreamAt(0));
                var n = await reader.LoadAsync((uint)output.Size).AsTask(ct);
                if (n != output.Size) continue;
                var image = new byte[n];
                reader.ReadBytes(image);
                return Convert.ToBase64String(image);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A missing or unsupported picture must not stop sharing text.
        }
        return null;
    }
}
