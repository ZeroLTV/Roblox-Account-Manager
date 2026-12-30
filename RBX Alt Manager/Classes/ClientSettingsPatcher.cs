using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RBX_Alt_Manager.Classes
{
    public static class ClientSettingsPatcher
    {
        private static readonly object PatchLock = new object();
        private static readonly string StateFile = Path.Combine(Environment.CurrentDirectory, "LowSpecState.json");

        /// <summary>
        /// Applies FPS, custom and low spec settings to the installed Roblox client.
        /// </summary>
        /// <returns>Problems the user should know about, empty if everything was applied</returns>
        public static List<string> PatchSettings()
        {
            lock (PatchLock) // Accounts can be launched at the same time
            {
                List<string> Problems = new List<string>();
                LowSpecOptions Options = LowSpecMode.Options;
                JObject State = LoadState();
                string OldState = State.ToString();

                void Try(string Name, Action Patch)
                {
                    try { Patch(); }
                    catch (Exception x)
                    {
                        Program.Logger.Error($"Failed to patch {Name}: {x}");
                        Problems.Add($"{Name}: {x.Message}");
                    }
                }

                Try("ClientAppSettings", () => PatchFlags(Options, State, Problems));
                try { LowSpecMode.FixWindowSize(); } catch (Exception x) { Program.Logger.Error($"Failed to check the window size: {x}"); } // Not worth a warning, and a broken file is reported below
                Try("Roblox settings", () => PatchClientSettings(Options, State, Problems));

                if (State.ToString() != OldState)
                    Try("LowSpecState", () => LowSpecMode.ReplaceFile(StateFile, State.ToString()));

                return Problems;
            }
        }

        private static void PatchFlags(LowSpecOptions Options, JObject State, List<string> Problems)
        {
            string CustomFN = AccountManager.General.Get("CustomClientSettings");
            bool UseCustom = !string.IsNullOrEmpty(CustomFN) && File.Exists(CustomFN);
            bool UnlockFPS = AccountManager.General.Get<bool>("UnlockFPS");
            Dictionary<string, string> Flags = Options.GetFlags();

            JObject FlagState = (JObject)State["Flags"];

            if (!UseCustom && !UnlockFPS && Flags.Count == 0 && ((JObject)FlagState["Originals"]).Count == 0) return;

            string VersionFolder = FindVersionFolder();

            if (VersionFolder == null)
            {
                Program.Logger.Error("Can't patch ClientAppSettings, couldn't find Roblox's version folder");
                Problems.Add("Roblox isn't installed, or is managed by another launcher.");
                return;
            }

            string SettingsFN = Path.Combine(VersionFolder, "ClientSettings", "ClientAppSettings.json");

            if (!string.Equals(FlagState.Value<string>("Path"), SettingsFN, StringComparison.OrdinalIgnoreCase)) // Roblox updated, the new version starts without any flags
            {
                FlagState["Path"] = SettingsFN;
                FlagState["Originals"] = new JObject();
            }

            if (UseCustom)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFN));
                File.Copy(CustomFN, SettingsFN, true);
                FlagState["Originals"] = new JObject();

                return;
            }

            JObject Settings = null;

            if (File.Exists(SettingsFN) && !File.ReadAllText(SettingsFN).TryParseJson(out Settings))
                File.Copy(SettingsFN, $"{SettingsFN}.bak", true); // Roblox can't read it either, but don't throw away something that was written by hand

            Settings ??= new JObject();

            JObject Originals = (JObject)FlagState["Originals"].DeepClone();

            bool Changed = new ManagedValues(Originals).Apply(Flags,
                Name => Settings[Name] == null || Settings[Name].Type == JTokenType.Null ? null : Settings[Name].Value<string>(),
                (Name, Value) => { if (Value == null) Settings.Remove(Name); else Settings[Name] = Value; });

            if (UnlockFPS)
            {
                int MaxFPS = AccountManager.General.Exists("MaxFPSValue") ? AccountManager.General.Get<int>("MaxFPSValue") : 240;

                if (Settings["DFIntTaskSchedulerTargetFps"]?.ToString() != MaxFPS.ToString())
                {
                    Settings["DFIntTaskSchedulerTargetFps"] = MaxFPS;
                    Changed = true;
                }
            }

            if (Changed)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFN));
                LowSpecMode.ReplaceFile(SettingsFN, Settings.ToString(Newtonsoft.Json.Formatting.None));
            }

            FlagState["Originals"] = Originals;
        }

        private static void PatchClientSettings(LowSpecOptions Options, JObject State, List<string> Problems)
        {
            Dictionary<string, string> Settings = Options.GetClientSettings();
            JObject Originals = (JObject)State["ClientSettings"];

            if (Settings.Count == 0 && Originals.Count == 0) return;

            FileInfo SettingsFile = LowSpecMode.FindClientSettings(LowSpecMode.RobloxFolder);

            if (SettingsFile == null)
            {
                Program.Logger.Error("Can't patch GlobalBasicSettings, the file doesn't exist");
                Problems.Add("Open Roblox once to create its settings file, the FPS limit and small window need it.");
                return;
            }

            Process[] Clients = Process.GetProcessesByName("RobloxPlayerBeta");

            foreach (Process Client in Clients) Client.Dispose();

            LowSpecMode.PatchClientSettings(SettingsFile, Settings, Originals, Clients.Length > 0);
        }

        private static JObject LoadState()
        {
            JObject State = null;

            try { if (File.Exists(StateFile)) File.ReadAllText(StateFile).TryParseJson(out State); }
            catch (Exception x) { Program.Logger.Error($"Failed to read {StateFile}: {x}"); }

            State ??= new JObject();

            if (!(State["Flags"] is JObject)) State["Flags"] = new JObject();
            if (!(State["Flags"]["Originals"] is JObject)) State["Flags"]["Originals"] = new JObject();
            if (!(State["ClientSettings"] is JObject)) State["ClientSettings"] = new JObject();

            return State;
        }

        private static string FindVersionFolder()
        {
            List<string> Folders = new List<string>();

            foreach (string Key in new[] { @"roblox-player\shell\open\command", @"roblox-player\DefaultIcon", @"roblox\DefaultIcon" })
                using (RegistryKey Command = Registry.ClassesRoot.OpenSubKey(Key))
                {
                    // Can look like: "C:\...\version-abc\RobloxPlayerBeta.exe" %1
                    Match Executable = Regex.Match(Command?.GetValue("") as string ?? string.Empty, @"^\s*""?([^""]+?\.exe)", RegexOptions.IgnoreCase);

                    if (Executable.Success) Folders.Add(Path.GetDirectoryName(Executable.Groups[1].Value));
                }

            if (!string.IsNullOrEmpty(AccountManager.CurrentVersion))
                foreach (string Root in new[] { LowSpecMode.RobloxFolder, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Roblox") })
                    Folders.Add(Path.Combine(Root, "Versions", AccountManager.CurrentVersion));

            return Folders.FirstOrDefault(IsVersionFolder);
        }

        private static bool IsVersionFolder(string Folder) =>
            !string.IsNullOrEmpty(Folder) && Path.GetFileName(Folder).StartsWith("version-", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(Folder, "RobloxPlayerBeta.exe"));
    }
}
