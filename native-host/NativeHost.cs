using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class NativeHost
{
    private const int MaxMessageBytes = 1024 * 1024;

    private static int Main()
    {
        try
        {
            Dictionary<string, object> message = ReadMessage();
            if (message == null)
            {
                return 0;
            }

            string action = ReadOptionalString(message, "action");
            if (action == "listProfiles")
            {
                SendMessage(new Dictionary<string, object>
                {
                    { "ok", true },
                    { "profiles", ListChromeProfiles() },
                });
            }
            else
            {
                OpenInProfile(ValidateOpenMessage(message));
                SendMessage(new Dictionary<string, object> { { "ok", true } });
            }
            return 0;
        }
        catch (Exception ex)
        {
            SendMessage(new Dictionary<string, object>
            {
                { "ok", false },
                { "error", ex.Message },
            });
            return 1;
        }
    }

    private static Dictionary<string, object> ReadMessage()
    {
        Stream input = Console.OpenStandardInput();
        byte[] header = new byte[4];
        int headerLength = ReadExact(input, header, 0, header.Length);

        if (headerLength == 0)
        {
            return null;
        }

        if (headerLength != header.Length)
        {
            throw new InvalidOperationException("Invalid native messaging header.");
        }

        int messageLength = BitConverter.ToInt32(header, 0);
        if (messageLength < 0 || messageLength > MaxMessageBytes)
        {
            throw new InvalidOperationException("Native message size is invalid.");
        }

        byte[] body = new byte[messageLength];
        if (ReadExact(input, body, 0, messageLength) != messageLength)
        {
            throw new InvalidOperationException("Unexpected end of native message.");
        }

        string json = Encoding.UTF8.GetString(body);
        object value = new JavaScriptSerializer().DeserializeObject(json);
        Dictionary<string, object> message = value as Dictionary<string, object>;
        if (message == null)
        {
            throw new InvalidOperationException("Message must be a JSON object.");
        }

        return message;
    }

    private static int ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        int total = 0;
        while (total < count)
        {
            int read = stream.Read(buffer, offset + total, count - total);
            if (read == 0)
            {
                return total;
            }
            total += read;
        }
        return total;
    }

    private static void SendMessage(Dictionary<string, object> message)
    {
        string json = new JavaScriptSerializer().Serialize(message);
        byte[] body = Encoding.UTF8.GetBytes(json);
        byte[] header = BitConverter.GetBytes(body.Length);
        Stream output = Console.OpenStandardOutput();
        output.Write(header, 0, header.Length);
        output.Write(body, 0, body.Length);
        output.Flush();
    }

    private static OpenRequest ValidateOpenMessage(Dictionary<string, object> message)
    {
        string url = ReadString(message, "url");
        string profileDirectory = ReadString(message, "profileDirectory").Trim();

        if (!Regex.IsMatch(url, @"^https?://", RegexOptions.IgnoreCase))
        {
            throw new InvalidOperationException("URL must start with http:// or https://.");
        }

        if (profileDirectory.Length == 0)
        {
            throw new InvalidOperationException("profileDirectory is required.");
        }

        return new OpenRequest(url, profileDirectory);
    }

    private static string ReadString(Dictionary<string, object> message, string key)
    {
        object value;
        if (!message.TryGetValue(key, out value) || !(value is string))
        {
            throw new InvalidOperationException(key + " is required.");
        }
        return (string)value;
    }

    private static string ReadOptionalString(Dictionary<string, object> message, string key)
    {
        object value;
        if (!message.TryGetValue(key, out value) || value == null)
        {
            return null;
        }
        return value as string;
    }

    private static List<Dictionary<string, object>> ListChromeProfiles()
    {
        string userDataDirectory = FindChromeUserDataDirectory();
        Dictionary<string, string> names = ReadProfileNamesFromLocalState(userDataDirectory);
        List<Dictionary<string, object>> profiles = new List<Dictionary<string, object>>();

        foreach (string directory in Directory.GetDirectories(userDataDirectory))
        {
            string profileDirectory = Path.GetFileName(directory);
            if (!IsChromeProfileDirectory(profileDirectory, directory))
            {
                continue;
            }

            string name;
            if (!names.TryGetValue(profileDirectory, out name) || string.IsNullOrWhiteSpace(name))
            {
                name = profileDirectory;
            }

            profiles.Add(new Dictionary<string, object>
            {
                { "name", name },
                { "profileDirectory", profileDirectory },
            });
        }

        profiles.Sort((left, right) =>
            string.Compare((string)left["profileDirectory"], (string)right["profileDirectory"], StringComparison.OrdinalIgnoreCase));

        return profiles;
    }

    private static string FindChromeUserDataDirectory()
    {
        string overridePath = Environment.GetEnvironmentVariable("CHROME_USER_DATA_DIR");
        string defaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Google\Chrome\User Data");

        string[] candidates = { overridePath, defaultPath };
        foreach (string candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Chrome User Data directory was not found. Set CHROME_USER_DATA_DIR to the full User Data path.");
    }

    private static Dictionary<string, string> ReadProfileNamesFromLocalState(string userDataDirectory)
    {
        Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string localStatePath = Path.Combine(userDataDirectory, "Local State");
        if (!File.Exists(localStatePath))
        {
            return names;
        }

        try
        {
            string json = File.ReadAllText(localStatePath, Encoding.UTF8);
            Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            Dictionary<string, object> profile = ReadDictionary(root, "profile");
            Dictionary<string, object> infoCache = ReadDictionary(profile, "info_cache");
            if (infoCache == null)
            {
                return names;
            }

            foreach (KeyValuePair<string, object> entry in infoCache)
            {
                Dictionary<string, object> profileInfo = entry.Value as Dictionary<string, object>;
                string name = ReadOptionalString(profileInfo, "name");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    names[entry.Key] = name;
                }
            }
        }
        catch
        {
            return names;
        }

        return names;
    }

    private static Dictionary<string, object> ReadDictionary(Dictionary<string, object> source, string key)
    {
        if (source == null)
        {
            return null;
        }

        object value;
        if (!source.TryGetValue(key, out value))
        {
            return null;
        }

        return value as Dictionary<string, object>;
    }

    private static bool IsChromeProfileDirectory(string profileDirectory, string fullPath)
    {
        if (profileDirectory == "System Profile")
        {
            return false;
        }

        if (profileDirectory == "Default" || Regex.IsMatch(profileDirectory, @"^Profile \d+$"))
        {
            return File.Exists(Path.Combine(fullPath, "Preferences"));
        }

        return false;
    }

    private static void OpenInProfile(OpenRequest request)
    {
        string chromePath = FindChromePath();
        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = chromePath,
            Arguments = Quote("--profile-directory=" + request.ProfileDirectory) + " " + Quote(request.Url),
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        Process process = Process.Start(startInfo);
        if (process != null)
        {
            process.StandardInput.Close();
            process.Dispose();
        }
    }

    private static string FindChromePath()
    {
        string[] candidates =
        {
            Environment.GetEnvironmentVariable("CHROME_PATH"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"),
        };

        foreach (string candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("chrome.exe was not found. Set CHROME_PATH to the full Chrome executable path.");
    }

    private static string Quote(string value)
    {
        StringBuilder quoted = new StringBuilder();
        quoted.Append('"');

        int backslashes = 0;
        foreach (char c in value)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                quoted.Append('\\', backslashes * 2 + 1);
                quoted.Append(c);
                backslashes = 0;
                continue;
            }

            quoted.Append('\\', backslashes);
            quoted.Append(c);
            backslashes = 0;
        }

        quoted.Append('\\', backslashes * 2);
        quoted.Append('"');
        return quoted.ToString();
    }

    private sealed class OpenRequest
    {
        public OpenRequest(string url, string profileDirectory)
        {
            Url = url;
            ProfileDirectory = profileDirectory;
        }

        public string Url { get; private set; }
        public string ProfileDirectory { get; private set; }
    }
}
