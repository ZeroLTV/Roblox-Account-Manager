using Newtonsoft.Json.Linq;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace RBX_Alt_Manager.Classes
{
    /// <summary>
    /// Headshots for the account list, only loaded for accounts that have been on screen.
    /// </summary>
    public static class Avatars
    {
        private static readonly HttpClient Client = new HttpClient();
        private static readonly ConcurrentDictionary<long, Image> Images = new ConcurrentDictionary<long, Image>();
        private static readonly HashSet<long> Requested = new HashSet<long>();
        private static readonly List<long> Queue = new List<long>();
        private static readonly Dictionary<long, int> Retries = new Dictionary<long, int>();

        public static event Action Loaded;

        /// <returns>null while the image is loading, or if it couldn't be loaded</returns>
        public static Image Get(long UserId)
        {
            if (Images.TryGetValue(UserId, out Image Image)) return Image;
            if (UserId <= 0 || AccountManager.General.Get<bool>("DisableImages")) return null;

            lock (Queue)
                if (Requested.Add(UserId))
                {
                    Queue.Add(UserId);

                    if (Queue.Count == 1) Task.Run(LoadQueue);
                }

            return null;
        }

        /// <summary>
        /// Roblox only starts rendering the image of an account nobody has looked at recently once it's asked for.
        /// </summary>
        private static async Task Retry(List<long> UserIds)
        {
            await Task.Delay(4000);

            lock (Queue)
                foreach (long UserId in UserIds)
                {
                    Retries.TryGetValue(UserId, out int Count);
                    Retries[UserId] = Count + 1;

                    if (Count < 5) Requested.Remove(UserId);
                }

            Loaded?.Invoke(); // Drawing the list asks for the missing images again
        }

        private static async Task LoadQueue()
        {
            await Task.Delay(200); // Every row asks for its own image, load them with one request

            long[] UserIds;

            lock (Queue)
            {
                UserIds = Queue.Take(100).ToArray();
                Queue.RemoveRange(0, UserIds.Length);

                if (Queue.Count > 0) Task.Run(LoadQueue);
            }

            try
            {
                string Response = await Client.GetStringAsync($"https://thumbnails.roblox.com/v1/users/avatar-headshot?size=48x48&format=Png&isCircular=false&userIds={string.Join(",", UserIds)}");

                List<long> Pending = new List<long>();

                foreach (JToken Avatar in JObject.Parse(Response)["data"])
                {
                    string Url = Avatar.Value<string>("imageUrl");

                    if (Avatar.Value<string>("state") == "Pending") { Pending.Add(Avatar.Value<long>("targetId")); continue; }

                    if (string.IsNullOrEmpty(Url)) continue;

                    using (MemoryStream Stream = new MemoryStream(await Client.GetByteArrayAsync(Url)))
                    using (Image Source = Image.FromStream(Stream))
                        Images[Avatar.Value<long>("targetId")] = new Bitmap(Source); // The copy doesn't need the stream to stay open
                }

                Loaded?.Invoke();

                if (Pending.Count > 0) await Retry(Pending);
            }
            catch (Exception x) { Program.Logger.Warn($"Couldn't load avatars: {x.Message}"); }
        }
    }
}
