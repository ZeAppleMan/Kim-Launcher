using System.IO;
using System.Text.Json;

namespace GameLauncher.Services;

public static class JsonFile
{
    /// <summary>File lama baru diganti setelah isi baru benar-benar ada di disk, jadi aman kalau PC mati mendadak.</summary>
    public static void Save<T>(string path, T value, JsonSerializerOptions? options = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create))
        {
            JsonSerializer.Serialize(stream, value, options);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }
}
