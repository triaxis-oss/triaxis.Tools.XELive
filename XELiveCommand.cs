using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
            var profiles = (await ProfileStore.ReadAsync()).Select(p => p.Profile).ToList();
            var stored = ProfileStore.Find(profiles, ProfileName) ?? ProfileStore.Find(profiles, null);
            var profile = Profile.Combine(ProfileStore.Resolve(profiles, stored), Overrides);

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
    }
}
