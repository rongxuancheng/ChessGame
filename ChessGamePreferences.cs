using System.Text.Json;

namespace ChessGame;

internal static class ChessGamePreferences
{
    private sealed class PreferenceData
    {
        public string ServerAddress { get; set; } = "";
        public bool AutoFlip { get; set; } = true;
        public Dictionary<string, string> RoomTokens { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChessGame", "preferences.json");
    private static readonly PreferenceData Data = Load();

    public static string ServerAddress => Data.ServerAddress;
    public static bool AutoFlip => Data.AutoFlip;

    public static void SaveServerAddress(string address)
    {
        Data.ServerAddress = address;
        Save();
    }

    public static void SaveAutoFlip(bool enabled)
    {
        Data.AutoFlip = enabled;
        Save();
    }

    public static string? GetRoomToken(string roomCode)
        => Data.RoomTokens.TryGetValue(roomCode, out string? token) ? token : null;

    public static void SaveRoomToken(string roomCode, string token)
    {
        Data.RoomTokens[roomCode] = token;
        Save();
    }

    private static PreferenceData Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<PreferenceData>(File.ReadAllText(FilePath)) ?? new PreferenceData();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (JsonException) { }
        return new PreferenceData();
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Data));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
