using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using triaxis.CommandLine;
using triaxis.CommandLine.ObjectOutput;

[assembly: Command("profile", Description = "Manage profiles")]

namespace XELive
{
    record ProfileEntry(
        string Name,
        bool IsDefault,
        string InheritFrom,
        string ConnectionString,
        [property: ObjectOutput(ObjectFieldVisibility.Extended)] string Source);

    [Command("profile", "ls", Description = "List profiles")]
    class ProfileListCommand
    {
        public async Task<IEnumerable<ProfileEntry>> ExecuteAsync()
        {
            var stored = await ProfileStore.ReadAsync();
            var profiles = stored.Select(s => s.Profile).ToList();
            return stored
                .Where(s => s.Profile.Name != null && s.Profile == ProfileStore.Find(profiles, s.Profile.Name))
                .Select(s =>
                {
                    var p = ProfileStore.Describe(profiles, s.Profile);
                    return new ProfileEntry(p.Name, p.IsDefault, p.InheritFrom, p.ConnectionString, s.Path);
                });
        }
    }

    [Command("profile", "show", Description = "Show the settings a profile runs with")]
    class ProfileShowCommand
    {
        [Argument(Description = "Profile name, the default profile if omitted", Required = false)]
        public string Name { get; set; }

        public async Task<Profile> ExecuteAsync()
        {
            var profiles = (await ProfileStore.ReadAsync()).Select(s => s.Profile).ToList();
            var stored = ProfileStore.Find(profiles, Name)
                ?? throw new CommandErrorException("Profile {Name} not found", Name ?? "default");
            return ProfileStore.Describe(profiles, stored);
        }
    }

    [Command("profile", "set", Description = "Create a profile in ~/.xelive.json, or change its settings")]
    class ProfileSetCommand
    {
        static readonly JsonSerializerOptions s_options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        };

        [Argument(Description = "Profile name")]
        public string Name { get; set; }
        [Option("--inherit-from", Description = "Profile to take the settings this one doesn't set from")]
        public string InheritFrom { get; set; }
        [Option("--default", Description = "Use this profile when --profile is not given")]
        public bool Default { get; set; }

        [Options]
        public Profile Values { get; set; }

        public async Task ExecuteAsync()
        {
            var profiles = (await ProfileStore.ReadAsync()).Select(s => s.Profile).ToList();
            if (InheritFrom != null)
            {
                if (InheritFrom.Equals(Name, StringComparison.OrdinalIgnoreCase))
                {
                    throw new CommandErrorException("Profile {Name} cannot inherit from itself", Name);
                }
                if (ProfileStore.Find(profiles, InheritFrom) == null)
                {
                    throw new CommandErrorException("Profile {Name} not found", InheritFrom);
                }
            }
            var builtIn = ProfileStore.Find(profiles, Name);

            await ProfileStore.EditAsync(stored =>
            {
                if (Default)
                {
                    foreach (var p in stored.OfType<JsonObject>())
                    {
                        p.Remove("isDefault");
                    }
                }

                var profile = ProfileStore.FindStored(stored, Name);
                if (profile == null)
                {
                    stored.Add(profile = new JsonObject { ["name"] = Name });
                    // a user profile replaces the built-in one of its name as a whole
                    if (builtIn != null)
                    {
                        Apply(profile, builtIn);
                    }
                }

                Values.InheritFrom = InheritFrom;
                Values.IsDefault = Default;
                Apply(profile, Values);
            });
        }

        static void Apply(JsonObject profile, Profile values)
        {
            foreach (var (key, value) in JsonSerializer.SerializeToNode(values, s_options).AsObject())
            {
                // lists left unset, such as list options left out on the command line, serialize as empty lists
                if (value is not JsonArray { Count: 0 })
                {
                    profile[key] = value.DeepClone();
                }
            }
        }
    }

    [Command("profile", "unset", Description = "Remove settings from a profile in ~/.xelive.json")]
    class ProfileUnsetCommand
    {
        [Argument(Description = "Profile name")]
        public string Name { get; set; }
        [Argument(Description = "Settings to remove, named as in the file, e.g. onlyDatabases", Required = true)]
        public string[] Settings { get; set; }

        public Task ExecuteAsync() => ProfileStore.EditAsync(profiles =>
        {
            var profile = ProfileStore.FindStored(profiles, Name) ?? throw ProfileStore.NotStored(Name);
            foreach (var setting in Settings)
            {
                if (setting.Equals("name", StringComparison.OrdinalIgnoreCase) || !profile.Remove(setting))
                {
                    throw new CommandErrorException("Cannot unset {Setting} of profile {Name}", setting, Name);
                }
            }
        });
    }

    [Command("profile", "rm", Description = "Remove a profile from ~/.xelive.json")]
    class ProfileRemoveCommand
    {
        [Argument(Description = "Profile name")]
        public string Name { get; set; }

        public Task ExecuteAsync() => ProfileStore.EditAsync(profiles =>
            profiles.Remove(ProfileStore.FindStored(profiles, Name) ?? throw ProfileStore.NotStored(Name)));
    }
}
