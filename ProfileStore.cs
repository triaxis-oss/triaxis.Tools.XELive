using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Crayon;

namespace XELive
{
    static class ProfileStore
    {
        static readonly string s_userPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".xelive.json");
        static readonly string s_builtInPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        public static async Task<List<(Profile Profile, string Path)>> ReadAsync()
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var res = new List<(Profile, string)>();

            foreach (var path in new[] { s_builtInPath, s_userPath })
            {
                if (!File.Exists(path))
                {
                    Console.Error.WriteLine($"Warning: {Output.Bright.Yellow($"Settings file {Output.Bold(path)} not found")}");
                    continue;
                }

                using var stream = File.OpenRead(path);
                var cfg = await JsonSerializer.DeserializeAsync<Configuration>(stream, opts);
                res.AddRange((cfg.Profiles ?? []).Select(p => (p, path)));
            }

            return res;
        }

        // later profiles override earlier ones of the same name, so the user's file wins over the built-in one
        public static Profile Find(IEnumerable<Profile> profiles, string name)
            => name != null
                ? profiles.LastOrDefault(p => p.Name == name)
                : profiles.LastOrDefault(p => p.IsDefault) ?? profiles.LastOrDefault(p => p.Name == "default");

        public static Profile Resolve(IEnumerable<Profile> profiles, Profile profile)
        {
            var profileMap = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in profiles.Where(p => p.Name != null))
            {
                profileMap[p.Name] = p;
            }

            while (!string.IsNullOrEmpty(profile.InheritFrom) && profileMap.TryGetValue(profile.InheritFrom, out var baseProfile))
            {
                profileMap.Remove(profile.InheritFrom);
                profile = Profile.Combine(baseProfile, profile);
            }

            return profile;
        }
    }
}
