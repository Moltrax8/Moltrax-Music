using System.Security.Cryptography;
using System.Text.Json;

namespace MoltraxMusic;

internal static class Settings
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoltraxMusicDesktop");
    private static readonly string Saved = Path.Combine(Folder, "connection.bin");
    private static readonly string Pending = Path.Combine(Folder, "setup.bin");

    internal static Pairing? Load()
    {
        var device=Read<Pairing>(Saved);
        return device is {Endpoint.IsAbsoluteUri:true} && device.Valid ? device : null;
    }
    internal static Draft? Resume() => Read<Draft>(Pending) is {Valid:true} draft ? draft : null;

    private static T? Read<T>(string file) where T : class
    {
        if (!File.Exists(file)) return null;
        try
        {
            var clear=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
            try { return JsonSerializer.Deserialize<T>(clear); }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        catch(Exception ex) when (StorageError(ex) || ex is JsonException or UriFormatException or ArgumentException)
        {
            return null;
        }
    }

    public static void Forget()
    {
        File.Delete(Pending);
        File.Delete(Saved);
    }

    public static void Save(this Pairing device)
    {
        if (!device.Valid)throw new InvalidDataException();
        Write(Saved,device);
        try { File.Delete(Pending); } catch (Exception ex) when(StorageError(ex)) { }
    }
    public static void Remember(this Draft draft)
    {
        if (!draft.Valid)throw new InvalidDataException();
        Write(Pending,draft);
    }

    internal static bool StorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or CryptographicException or System.Security.SecurityException;

    private static void Write<T>(string file,T value)
    {
        Directory.CreateDirectory(Folder);
        var clear=JsonSerializer.SerializeToUtf8Bytes(value);
        try
        {
            var encrypted=ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser);
            var temporary=file+".tmp";
            File.WriteAllBytes(temporary,encrypted);
            File.Move(temporary,file,true);
        }
        finally { CryptographicOperations.ZeroMemory(clear); }
    }
}
