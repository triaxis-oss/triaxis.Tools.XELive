using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Crayon;
using Microsoft.Data.SqlClient;
using triaxis.CommandLine;

namespace XELive
{
    static class ProfileStore
    {
        static readonly string s_userPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".xelive.json");
        static readonly string s_builtInPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        static readonly JsonNodeOptions s_nodeOptions = new() { PropertyNameCaseInsensitive = true };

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
                Configuration cfg;
                try
                {
                    cfg = await JsonSerializer.DeserializeAsync<Configuration>(stream, opts);
                }
                catch (JsonException e)
                {
                    throw Invalid(path, e);
                }
                res.AddRange((cfg?.Profiles ?? []).Select(p => (p, path)));
            }

            return res;
        }

        // later profiles override earlier ones of the same name, so the user's file wins over the built-in one
        public static Profile Find(IEnumerable<Profile> profiles, string name)
            => name != null
                ? profiles.LastOrDefault(p => p.Name == name)
                : profiles.LastOrDefault(p => p.IsDefault) ?? profiles.LastOrDefault(p => p.Name == "default");

        public static Profile Describe(IEnumerable<Profile> profiles, Profile stored)
        {
            var effective = Profile.Combine(Resolve(profiles, stored), new Profile());
            effective.IsDefault = stored == Find(profiles, null);
            effective.InheritFrom = stored.InheritFrom;
            effective.ConnectionString = MaskPassword(effective.ConnectionString);
            return effective;
        }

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

        static string MaskPassword(string connectionString)
        {
            SqlConnectionStringBuilder builder;
            try
            {
                builder = new SqlConnectionStringBuilder(connectionString);
            }
            catch (ArgumentException e)
            {
                return $"(invalid: {e.Message})";
            }
            if (builder.Password.Length == 0)
            {
                return connectionString;
            }
            builder.Password = "***";
            return builder.ConnectionString;
        }

        public static async Task EditAsync(Action<JsonArray> edit)
        {
            JsonObject root;
            try
            {
                root = File.Exists(s_userPath)
                    ? JsonNode.Parse(await File.ReadAllTextAsync(s_userPath), s_nodeOptions) as JsonObject ?? throw new JsonException("The root is not an object.")
                    : new JsonObject();
            }
            catch (JsonException e)
            {
                throw Invalid(s_userPath, e);
            }
            if (root["profiles"] is not JsonArray profiles)
            {
                root["profiles"] = profiles = new JsonArray();
            }

            edit(profiles);

            await File.WriteAllTextAsync(s_userPath, root.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            }) + Environment.NewLine);
        }

        public static JsonObject FindStored(JsonArray profiles, string name)
            => profiles.OfType<JsonObject>().LastOrDefault(p => (string)p["name"] == name);

        public static CommandErrorException NotStored(string name)
            => new("Profile {Name} not found in {Path}", name, s_userPath);

        static CommandErrorException Invalid(string path, JsonException e)
            => new("Settings file {Path} is invalid: {Reason}", path, e.Message);
    }
}
