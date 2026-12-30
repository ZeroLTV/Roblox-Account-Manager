using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace RBX_Alt_Manager.Classes
{
    public enum LowSpecPreset { Off, Balanced, Low, Minimum, Custom }

    /// <summary>
    /// Lowers the resource usage of the Roblox client.
    /// Roblox ignores every local fast flag that isn't on its allowlist, so only allowlisted flags are used here:
    /// https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569
    /// The FPS flag isn't on that list, which is why the FPS limit goes through GlobalBasicSettings (the in-game settings) instead.
    /// </summary>
    public class LowSpecOptions
    {
        public const int MinFps = 5, MaxFps = 240, DefaultFps = 30;

        public LowSpecPreset Preset;
        public bool LowQuality, LowTextures, FreezeLighting, NoGrass, GraySky, SimpleModels, SmallWindow, LimitFps, LowPriority;
        public int Fps = DefaultFps;

        public static LowSpecOptions FromPreset(LowSpecPreset Preset) => Preset switch
        {
            LowSpecPreset.Balanced => new LowSpecOptions { Preset = Preset, LowTextures = true, NoGrass = true, LimitFps = true, Fps = 60 },
            LowSpecPreset.Low => new LowSpecOptions { Preset = Preset, LowQuality = true, LowTextures = true, NoGrass = true, SimpleModels = true, SmallWindow = true, LimitFps = true, Fps = 30 },
            LowSpecPreset.Minimum => new LowSpecOptions { Preset = Preset, LowQuality = true, LowTextures = true, FreezeLighting = true, NoGrass = true, GraySky = true, SimpleModels = true, SmallWindow = true, LimitFps = true, Fps = 15, LowPriority = true },
            _ => new LowSpecOptions { Preset = Preset }
        };

        public static LowSpecOptions Load(IniSection Section)
        {
            if (!Enum.TryParse(Section.Get("Preset"), out LowSpecPreset Preset) || !Enum.IsDefined(typeof(LowSpecPreset), Preset)) Preset = LowSpecPreset.Off;
            if (Preset != LowSpecPreset.Custom) return FromPreset(Preset);

            bool Read(string Name) => bool.TryParse(Section.Get(Name), out bool Value) && Value;

            return new LowSpecOptions
            {
                Preset = Preset,
                LowQuality = Read("LowQuality"),
                LowTextures = Read("LowTextures"),
                FreezeLighting = Read("FreezeLighting"),
                NoGrass = Read("NoGrass"),
                GraySky = Read("GraySky"),
                SimpleModels = Read("SimpleModels"),
                SmallWindow = Read("SmallWindow"),
                LimitFps = Read("LimitFps"),
                LowPriority = Read("LowPriority"),
                Fps = int.TryParse(Section.Get("Fps"), out int Fps) ? Fps.Clamp(MinFps, MaxFps) : DefaultFps
            };
        }

        public void Save(IniSection Section)
        {
            void Write(string Name, bool Value) => Section.Set(Name, Value ? "true" : "false");

            Section.Set("Preset", Preset.ToString());
            Write("LowQuality", LowQuality);
            Write("LowTextures", LowTextures);
            Write("FreezeLighting", FreezeLighting);
            Write("NoGrass", NoGrass);
            Write("GraySky", GraySky);
            Write("SimpleModels", SimpleModels);
            Write("SmallWindow", SmallWindow);
            Write("LimitFps", LimitFps);
            Write("LowPriority", LowPriority);
            Section.Set("Fps", Fps.ToString(CultureInfo.InvariantCulture));
        }

        public Dictionary<string, string> GetFlags()
        {
            var Flags = new Dictionary<string, string>();

            if (LowQuality)
            {
                Flags["DFIntDebugFRMQualityLevelOverride"] = "1";
                Flags["FIntDebugForceMSAASamples"] = "1";
            }

            if (LowTextures)
            {
                Flags["DFFlagTextureQualityOverrideEnabled"] = "True";
                Flags["DFIntTextureQualityOverride"] = "0";
            }

            if (FreezeLighting) Flags["DFFlagDebugPauseVoxelizer"] = "True";
            if (GraySky) Flags["FFlagDebugSkyGray"] = "True";

            if (NoGrass)
            {
                Flags["FIntFRMMinGrassDistance"] = "0";
                Flags["FIntFRMMaxGrassDistance"] = "0";
                Flags["FIntGrassMovementReducedMotionFactor"] = "0";
            }

            if (SimpleModels)
            {
                Flags["DFIntCSGLevelOfDetailSwitchingDistance"] = "0";
                Flags["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = "0";
                Flags["DFIntCSGLevelOfDetailSwitchingDistanceL23"] = "0";
                Flags["DFIntCSGLevelOfDetailSwitchingDistanceL34"] = "0";
            }

            return Flags;
        }

        /// <returns>Entries of GlobalBasicSettings as "element type/name", with the content of the element</returns>
        public Dictionary<string, string> GetClientSettings()
        {
            var Settings = new Dictionary<string, string>();

            if (LowQuality) Settings["token/SavedQualityLevel"] = "1"; // Same as the in-game slider, still works if Roblox removes the debug flags from the allowlist

            if (SmallWindow)
            {
                Settings["bool/Fullscreen"] = "false";
                Settings["bool/StartMaximized"] = "false"; // The size is ignored while this is on
                Settings["Vector2/StartScreenSize"] = "<X>800</X><Y>600</Y>";
            }

            if (LimitFps) Settings["int/FramerateCap"] = Fps.ToString(CultureInfo.InvariantCulture);

            return Settings;
        }
    }

    /// <summary>
    /// Remembers the value each entry had before it was changed, so turning an option off puts the user's own value back.
    /// </summary>
    public class ManagedValues
    {
        private readonly JObject Originals;

        public ManagedValues(JObject Originals) => this.Originals = Originals;

        /// <param name="KeepOriginals">Keep remembering restored entries, a client that's still open writes its own copy of the settings when it closes</param>
        /// <returns>true if anything was changed</returns>
        public bool Apply(Dictionary<string, string> Desired, Func<string, string> Get, Action<string, string> Set, bool KeepOriginals = false)
        {
            bool Changed = false;

            void Update(string Name, string Value)
            {
                if (Get(Name) == Value) return;

                Set(Name, Value);
                Changed = true;
            }

            foreach (string Name in Originals.Properties().Select(Property => Property.Name).Where(Name => !Desired.ContainsKey(Name)).ToList())
            {
                Update(Name, Originals[Name].Type == JTokenType.Null ? null : Originals[Name].Value<string>());

                if (!KeepOriginals) Originals.Remove(Name);
            }

            foreach (var Entry in Desired)
            {
                if (!Originals.ContainsKey(Entry.Key)) Originals[Entry.Key] = Get(Entry.Key);

                Update(Entry.Key, Entry.Value);
            }

            return Changed;
        }
    }

    public static class LowSpecMode
    {
        private static readonly Regex SettingsFileRegex = new Regex(@"^GlobalBasicSettings_(\d+)\.xml$", RegexOptions.IgnoreCase); // Skips GlobalBasicSettings_13_Studio.xml
        public static string RobloxFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");

        private static int WatchingPriority = 0;
        private static DateTime WatchUntil;

        public static LowSpecOptions Options => LowSpecOptions.Load(AccountManager.LowSpec);

        public static FileInfo FindClientSettings(string RobloxFolder)
        {
            DirectoryInfo Folder = new DirectoryInfo(RobloxFolder);

            if (!Folder.Exists) return null;

            return Folder.GetFiles("GlobalBasicSettings_*.xml")
                .Where(File => SettingsFileRegex.IsMatch(File.Name))
                .OrderByDescending(File => int.TryParse(SettingsFileRegex.Match(File.Name).Groups[1].Value, out int Version) ? Version : 0)
                .FirstOrDefault();
        }

        /// <summary>
        /// Edits the settings file Roblox's in-game menu uses, everything except the given entries is left untouched.
        /// </summary>
        public static void PatchClientSettings(FileInfo SettingsFile, Dictionary<string, string> Desired, JObject Originals, bool ClientsRunning)
        {
            if (Desired.Count == 0 && Originals.Count == 0) return;

            XDocument Document = XDocument.Load(SettingsFile.FullName, LoadOptions.PreserveWhitespace);
            XElement Properties = Document.Root?.Elements("Item").FirstOrDefault(Item => (string)Item.Attribute("class") == "UserGameSettings")?.Element("Properties");

            if (Properties == null) throw new InvalidDataException($"{SettingsFile.Name} doesn't contain UserGameSettings");

            XElement Find(string Entry) => Properties.Elements(Entry.Split('/')[0]).FirstOrDefault(Element => (string)Element.Attribute("name") == Entry.Split('/')[1]);

            string Get(string Entry) => Find(Entry) is XElement Element ? string.Concat(Element.Nodes().Select(Node => Node.ToString(SaveOptions.DisableFormatting))) : null;

            void Set(string Entry, string Value)
            {
                XElement Element = Find(Entry);

                if (Value == null) { Element?.Remove(); return; }

                if (Element == null)
                    Properties.Add(Element = new XElement(Entry.Split('/')[0], new XAttribute("name", Entry.Split('/')[1])));

                Element.ReplaceNodes(XElement.Parse($"<Content>{Value}</Content>", LoadOptions.PreserveWhitespace).Nodes());
            }

            // Work on a copy so nothing is remembered unless the file was actually written
            JObject Updated = (JObject)Originals.DeepClone();

            if (new ManagedValues(Updated).Apply(Desired, Get, Set, ClientsRunning))
            {
                if (SettingsFile.IsReadOnly) throw new UnauthorizedAccessException($"{SettingsFile.Name} is read-only");

                ReplaceFile(SettingsFile.FullName, $"{Document.Declaration}{Document.ToString(SaveOptions.DisableFormatting)}"); // ToString leaves out the xml declaration
            }

            Originals.ReplaceAll(Updated.Properties().ToArray());
        }

        /// <summary>
        /// A client that's closed while its black screen is on saves the size it was shrunk to, the next one would open at that size.
        /// </summary>
        public static void FixWindowSize()
        {
            FileInfo SettingsFile = FindClientSettings(RobloxFolder);

            if (SettingsFile == null || SettingsFile.IsReadOnly) return;

            XDocument Document = XDocument.Load(SettingsFile.FullName, LoadOptions.PreserveWhitespace);
            XElement Size = Document.Descendants("Vector2").FirstOrDefault(Element => (string)Element.Attribute("name") == "StartScreenSize");

            bool TooSmall(string Axis, double Minimum) => double.TryParse(Size?.Element(Axis)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double Value) && Value > 0 && Value < Minimum;

            if (!TooSmall("X", 400) && !TooSmall("Y", 300)) return;

            Size.Element("X").Value = "800";
            Size.Element("Y").Value = "600";

            ReplaceFile(SettingsFile.FullName, $"{Document.Declaration}{Document.ToString(SaveOptions.DisableFormatting)}");
        }

        /// <summary>
        /// Writes to a temporary file first, a crash or full disk can't leave the user with half a settings file.
        /// </summary>
        public static void ReplaceFile(string FileName, string Contents)
        {
            string Temp = $"{FileName}.ramtmp";

            File.WriteAllText(Temp, Contents);

            if (File.Exists(FileName))
                File.Replace(Temp, FileName, null);
            else
                File.Move(Temp, FileName);
        }

        /// <summary>
        /// Lowers the priority of Roblox clients as they open, the client takes a while to appear after launching.
        /// </summary>
        public static async Task LowerPriority()
        {
            if (!Options.LowPriority) return;

            WatchUntil = DateTime.UtcNow.AddSeconds(120);

            if (Interlocked.Exchange(ref WatchingPriority, 1) == 1) return; // The loop that's already running covers this launch too

            try
            {
                while (DateTime.UtcNow < WatchUntil && Options.LowPriority)
                {
                    foreach (Process process in Process.GetProcessesByName("RobloxPlayerBeta"))
                        using (process)
                            try { if (process.PriorityClass == ProcessPriorityClass.Normal) process.PriorityClass = ProcessPriorityClass.BelowNormal; }
                            catch { } // Already closed, or Roblox's second process which can't be accessed

                    await Task.Delay(2000);
                }
            }
            finally { Interlocked.Exchange(ref WatchingPriority, 0); }
        }
    }
}
