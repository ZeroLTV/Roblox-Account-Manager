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

                foreach (JToken Avatar in JObject.Parse(Response)["data"])
                {
                    string Url = Avatar.Value<string>("imageUrl");

                    if (string.IsNullOrEmpty(Url)) continue;

                    using (MemoryStream Stream = new MemoryStream(await Client.GetByteArrayAsync(Url)))
                    using (Image Source = Image.FromStream(Stream))
                        Images[Avatar.Value<long>("targetId")] = new Bitmap(Source); // The copy doesn't need the stream to stay open
                }

                Loaded?.Invoke();
            }
            catch (Exception x) { Program.Logger.Warn($"Couldn't load avatars: {x.Message}"); }
        }
    }
}
