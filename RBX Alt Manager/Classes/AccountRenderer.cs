using RBX_Alt_Manager.Forms;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RBX_Alt_Manager.Classes
{
    /// <summary>
    /// Draws the avatar and username of an account, with what the account is currently doing below it.
    /// </summary>
    public class AccountRenderer : BrightIdeasSoftware.BaseRenderer
    {
        private static readonly Color[] TileColors = { Color.FromArgb(0xD9, 0x57, 0x4A), Color.FromArgb(0xF0, 0xB4, 0x29), Color.FromArgb(0x3D, 0x8F, 0x68), Color.FromArgb(0x4C, 0x76, 0xC9), Color.FromArgb(0x8A, 0x6B, 0xBE), Color.FromArgb(0x7A, 0x8A, 0xA8) };

        public static (string Text, Color Color) GetStatus(Account account)
        {
            if (!string.IsNullOrEmpty(account.LaunchError)) return (account.LaunchError, Skin.Bad);

            var (Text, Color) = GetActivity(account);

            return !BlackScreen.IsOn(account) ? (Text, Color) : (string.IsNullOrEmpty(Text) ? "Black screen" : $"{Text}, black screen", Color);
        }

        private static (string Text, Color Color) GetActivity(Account account)
        {
            if (!string.IsNullOrEmpty(account.LaunchStatus)) return (account.LaunchStatus, ThemeEditor.AccountForeground);

            if (AccountManager.General.Get<bool>("ShowPresence") && account.Presence != null)
                switch (account.Presence.userPresenceType)
                {
                    case UserPresenceType.InGame: return ("In game", Skin.Good);
                    case UserPresenceType.InStudio: return ("In studio", Skin.Good);
                    case UserPresenceType.Online: return ("Online", Skin.Good);
                }

            double Days = (DateTime.Now - account.LastUse).TotalDays;

            if (Days > 20 && account.LastUse.Year > 2000 && !AccountManager.General.Get<bool>("DisableAgingAlert")) return ($"Unused for {(int)Days} days", Skin.Bad);

            return AccountManager.General.Get<bool>("ShowPresence") && account.Presence != null ? ("Offline", Skin.Muted) : (string.Empty, Skin.Muted);
        }

        public override void Render(Graphics g, Rectangle r)
        {
            DrawBackground(g, r);

            if (!(RowObject is Account account) || r.Width < Skin.Scaled(30)) return;

            int Size = Skin.Scaled(28);
            Rectangle Tile = new Rectangle(r.X + Skin.Scaled(8), r.Y + (r.Height - Size) / 2, Size, Size);
            Color Fill = TileColors[(int)(Math.Abs(account.UserID) % TileColors.Length)];
            Color Back = IsItemSelected ? ThemeEditor.Selection : ThemeEditor.AccountBackground;

            if (Avatars.Get(account.UserID) is Image Avatar)
            {
                Skin.FillBox(g, Tile, ThemeEditor.ButtonsBackground, ThemeEditor.ButtonsBackground);

                InterpolationMode Old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                lock (Avatar) g.DrawImage(Avatar, Tile);
                g.InterpolationMode = Old;
            }
            else
            {
                Skin.FillBox(g, Tile, Fill, Fill);
                TextRenderer.DrawText(g, string.IsNullOrEmpty(account.Username) ? "?" : account.Username.Substring(0, 1).ToUpper(), Font, Tile, Skin.On(Fill), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsTranslateTransform);
            }

            const TextFormatFlags Flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsTranslateTransform; // Rows are drawn to a buffer that's offset
            var (Status, StatusColor) = GetStatus(account);
            Rectangle Text = Rectangle.FromLTRB(Tile.Right + Skin.Scaled(8), r.Y + Skin.Scaled(3), r.Right - Skin.Scaled(4), r.Bottom - Skin.Scaled(3));
            Color NameColor = Skin.Readable(ThemeEditor.AccountForeground, Back);

            if (string.IsNullOrEmpty(Status))
            {
                TextRenderer.DrawText(g, account.Username, Font, Text, NameColor, Flags);
                return;
            }

            using (Font Small = new Font(Font.FontFamily, Font.SizeInPoints * 0.9f))
            {
                int Half = Text.Height / 2;

                TextRenderer.DrawText(g, account.Username, Font, new Rectangle(Text.X, Text.Y, Text.Width, Half), NameColor, Flags);
                TextRenderer.DrawText(g, Status, Small, new Rectangle(Text.X, Text.Y + Half, Text.Width, Half), Skin.Contrast(StatusColor, Back) >= 4.5 ? StatusColor : NameColor, Flags);
            }
        }
    }
}
