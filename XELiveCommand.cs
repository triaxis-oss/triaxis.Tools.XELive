using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Crayon;
using triaxis.CommandLine;

namespace XELive
{
    [Command(Description = "Simple tool for live monitoring of commands executed on Sql Server using XEvents")]
    class XELiveCommand
    {
        [Option("--profile", "-p", Description = "Name of the base profile to use (configured in ~/.xelive.json)")]
        public string ProfileName { get; set; }
        [Option("--query", "-q", Description = "Filtering expression (WHERE in CREATE EVENT SESSION ADD EVENT)")]
        public string Query { get; set; }

        [Options]
        public Profile Overrides { get; set; }

        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            var profile = await ResolveProfile();

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var run = new XEStreamer(profile).Run(Query, cts.Token);
            await Task.WhenAny(run, Task.Run(WaitForQuit));
            cts.Cancel();
            await run;
        }

        static void WaitForQuit()
        {
            if (Console.IsInputRedirected)
            {
                Console.ReadLine();
                return;
            }

            while (Console.ReadKey(true).Key is not (ConsoleKey.Q or ConsoleKey.Escape))
            {
            }
        }

        async Task<Profile> ResolveProfile()
        {
            var profiles = ReadConfigurations(
                Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".xelive.json")
            );

            Profile nameDefault = null, cfgDefault = null, selected = null;
            var profileMap = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);

            await foreach (var p in profiles)
            {
                if (p.IsDefault)
                    cfgDefault = p;
                if (ProfileName != null && p.Name == ProfileName)
                    selected = p;
                if (p.Name == "default")
                    nameDefault = p;
                if (p.Name != null)
                    profileMap[p.Name] = p;
            }

            var profile = selected ?? cfgDefault ?? nameDefault;
            while (!string.IsNullOrEmpty(profile.InheritFrom) && profileMap.TryGetValue(profile.InheritFrom, out var baseProfile))
            {
                profileMap.Remove(profile.InheritFrom);
                profile = Profile.Combine(baseProfile, profile);
            }

            return Profile.Combine(profile, Overrides);
        }

        static async IAsyncEnumerable<Profile> ReadConfigurations(params string[] paths)
        {
            var opts = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            };

            foreach (string path in paths)
            {
                if (File.Exists(path))
                {
                    using (var stream = File.OpenRead(path))
                    {
                        var cfg = await JsonSerializer.DeserializeAsync<Configuration>(stream, opts);
                        foreach (var profile in cfg.Profiles ?? Array.Empty<Profile>())
                        {
                            yield return profile;
                        }
                    }
                }
                else
                {
                    Console.WriteLine($"Warning: {Output.Bright.Yellow($"Settings file {Output.Bold(path)} not found")}");
                }
            }
        }
    }
}
