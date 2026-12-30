using RBX_Alt_Manager.Forms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RBX_Alt_Manager.Classes
{
    /// <summary>
    /// Hides the game of chosen accounts behind a black window while they stay in the server.
    /// Nothing outside of the client can turn its 3D rendering off, so the client is shrunk to a few pixels and minimized instead. That's done through its window only, the process isn't touched.
    /// Everything here runs on the UI thread, except for looking up the clients.
    /// </summary>
    public static class BlackScreen
    {
        private const string Field = "BlackScreen";
        private static readonly Size Shrunk = new Size(160, 120);

        public static int StartupDelay = 15; // Seconds, the client creates and places its window while it's starting

        private class Client
        {
            public int Id;
            public IntPtr Window;
            public string TrackerID;
        }

        private class Cover
        {
            public Client Client;
            public Account Account;
            public Rectangle Original; // Without being maximized
            public bool Maximized;
            public BlackWindow Window;
            public Point Origin;
            public bool WasMinimized;
        }

        private static readonly List<Cover> Covers = new List<Cover>();
        private static Timer Timer;
        private static bool Updating;

        public static bool IsOn(Account account) => account.GetField(Field) == "true";
        public static bool IsCovered(IntPtr Window) => Covers.Any(Cover => Cover.Client.Window == Window);

        public static void Start()
        {
            if (Timer != null) return;

            Timer = new Timer { Interval = 2000 };
            Timer.Tick += async (s, e) => await Update();
            Timer.Start();
        }

        private static bool Remember => AccountManager.General.Get<bool>("RememberBlackScreen");

        private static void Forget(List<Account> Accounts)
        {
            if (Accounts.Count == 0) return;

            foreach (Account account in Accounts)
            {
                account.Fields.Remove(Field);
                AccountManager.Instance.OnBlackScreenChanged(account);
            }

            AccountManager.SaveAccounts(true);
        }

        /// <summary>Called when the accounts are loaded, that's only after the password is entered if there is one</summary>
        public static void AccountsLoaded()
        {
            if (!Remember) Forget(AccountManager.AccountsList.Where(IsOn).ToList());
        }

        public static void Set(IEnumerable<Account> Accounts, bool On)
        {
            foreach (Account account in Accounts)
                if (On) account.Fields[Field] = "true"; else account.Fields.Remove(Field);

            AccountManager.SaveAccounts(true);
            _ = Update();
        }

        /// <summary>Puts every client back, the accounts stay chosen for the next time the account manager is opened unless that's turned off</summary>
        public static void RestoreAll()
        {
            Timer?.Stop();

            foreach (Cover Cover in Covers.ToList()) Remove(Cover, false);
        }

        public static async Task Update()
        {
            if (Updating) return;

            Updating = true;

            try
            {
                if (Covers.Count == 0 && !AccountManager.AccountsList.Any(IsOn)) return;

                List<Client> Clients = await Task.Run(FindClients);

                AccountManager.Instance.InvokeIfRequired(() => Apply(Clients)); // The windows have to belong to the UI thread
            }
            catch (Exception x) { Program.Logger.Error($"Failed to update black screens: {x}"); }
            finally { Updating = false; }
        }

        private static void Apply(List<Client> Clients)
        {
            if (Timer != null && !Timer.Enabled) return; // Closed while looking for the clients

            List<Account> Chosen = AccountManager.AccountsList.Where(IsOn).ToList();

            foreach (Cover Cover in Covers.ToList())
            {
                if (!IsWindow(Cover.Client.Window))
                {
                    Covers.Remove(Cover);
                    Cover.Window.Close();

                    if (!Remember && !Covers.Any(Other => Other.Account == Cover.Account))
                    {
                        Forget(new List<Account> { Cover.Account });
                        Chosen.Remove(Cover.Account);
                    }
                }
                else if (!Chosen.Contains(Cover.Account))
                    Remove(Cover, false);
                else if (IsIconic(Cover.Client.Window))
                    Cover.WasMinimized = true;
                else if (Cover.WasMinimized) // Opened from the taskbar
                    TurnOff(Cover, false);
                else
                    ShowWindowAsync(Cover.Client.Window, SW_SHOWMINNOACTIVE); // A scan after shrinking it, a minimized client doesn't notice its new size
            }

            foreach (Client Client in Clients)
                if (!IsCovered(Client.Window) && Chosen.FirstOrDefault(account => account.BrowserTrackerID == Client.TrackerID && IsOn(account)) is Account account)
                    Add(Client, account);
        }

        private static List<Client> FindClients()
        {
            List<Client> Clients = new List<Client>();

            foreach (Process process in Process.GetProcessesByName("RobloxPlayerBeta"))
                using (process)
                    try
                    {
                        if (process.MainWindowHandle == IntPtr.Zero || (DateTime.Now - process.StartTime).TotalSeconds < StartupDelay) continue;

                        Match Tracker = Regex.Match(process.GetCommandLine() ?? string.Empty, @"\-b (\d+)");

                        if (Tracker.Success) Clients.Add(new Client { Id = process.Id, Window = process.MainWindowHandle, TrackerID = Tracker.Groups[1].Value });
                    }
                    catch { } // Already closed, or Roblox's second process which can't be accessed

            return Clients;
        }

        private static void Add(Client Client, Account account)
        {
            WINDOWPLACEMENT Original = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };

            if (!GetWindowPlacement(Client.Window, ref Original)) return;

            Rectangle Normal = Rectangle.FromLTRB(Original.Left, Original.Top, Original.Right, Original.Bottom);

            if (Normal.Width < 400 || Normal.Height < 300) Normal.Size = new Size(800, 600); // Still shrunk from the last time, happens if the account manager didn't get to put it back

            Screen Monitor = Screen.FromRectangle(Normal);
            Rectangle Area = Monitor.WorkingArea;

            Normal.Offset(Area.X - Monitor.Bounds.X, Area.Y - Monitor.Bounds.Y); // Placements don't count a taskbar that's at the top or left

            Rectangle Bounds = Normal;

            if (Bounds.Width >= Area.Width || Bounds.Height >= Area.Height) // Fullscreen, don't black out the whole desktop
                Bounds = new Rectangle(Area.X + (Area.Width - 800) / 2, Area.Y + (Area.Height - 600) / 2, 800, 600);

            Cover Cover = new Cover { Client = Client, Account = account, Original = Normal, Origin = Bounds.Location };

            Cover.Maximized = Original.showCmd == SW_SHOWMAXIMIZED || (Original.showCmd == SW_SHOWMINIMIZED && (Original.flags & WPF_RESTORETOMAXIMIZED) != 0);


            Cover.Window = new BlackWindow(account) { Bounds = Bounds };
            Cover.Window.ShowGame += (s, e) => TurnOff(Cover, true);
            Covers.Add(Cover);

            Cover.Window.Show();
            SetWindowPos(Cover.Window.Handle, Client.Window, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE); // Right below the client, so it doesn't end up in front of what the user is doing

            if (IsZoomed(Client.Window) || IsIconic(Client.Window)) ShowWindowAsync(Client.Window, SW_SHOWNOACTIVATE);

            SetWindowPos(Client.Window, IntPtr.Zero, Bounds.X, Bounds.Y, Shrunk.Width, Shrunk.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSENDCHANGING | SWP_ASYNCWINDOWPOS); // NOSENDCHANGING goes below the client's minimum size

            Program.Logger.Info($"Black screen on for {account.Username} ({Client.Id})");
        }

        private static void TurnOff(Cover Cover, bool Activate)
        {
            Cover.Account.Fields.Remove(Field);

            foreach (Cover Other in Covers.Where(Other => Other.Account == Cover.Account).ToList())
                Remove(Other, Activate && Other == Cover);

            AccountManager.SaveAccounts(true);
            AccountManager.Instance.OnBlackScreenChanged(Cover.Account);
        }

        private static void Remove(Cover Cover, bool Activate)
        {
            Covers.Remove(Cover);

            IntPtr Window = Cover.Client.Window;
            Rectangle Bounds = Cover.Original;

            Bounds.Offset(Cover.Window.Left - Cover.Origin.X, Cover.Window.Top - Cover.Origin.Y); // The game comes back where the black window was dragged to

            if (IsWindow(Window))
            {
                // None of these wait for the client, one that's frozen would freeze the account manager too
                ShowWindowAsync(Window, SW_SHOWNOACTIVATE);
                SetWindowPos(Window, IntPtr.Zero, Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);

                if (Cover.Maximized) ShowWindowAsync(Window, SW_SHOWMAXIMIZED);
                if (Activate) SetForegroundWindow(Window);
            }

            Cover.Window.Close();
        }

        private class BlackWindow : Form
        {
            public event EventHandler ShowGame;

            private readonly Account Account;

            public BlackWindow(Account account)
            {
                Account = account;
                Text = AccessibleName = "Black Screen";
                BackColor = Color.Black;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                ShowInTaskbar = false;
                ResizeRedraw = true;
                DoubleBuffered = true;
                Font = new Font("Segoe UI", 9f * Program.Scale);
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams Params = base.CreateParams;
                    Params.ExStyle |= 0x80; // WS_EX_TOOLWINDOW, leaves it out of alt+tab

                    return Params;
                }
            }

            protected override void WndProc(ref Message m)
            {
                const int WM_NCHITTEST = 0x84, WM_NCLBUTTONDBLCLK = 0xA3, WM_CLOSE = 0x10, HTCAPTION = 2;

                if (m.Msg == WM_NCHITTEST) { m.Result = (IntPtr)HTCAPTION; return; } // Drag it from anywhere
                if (m.Msg == WM_NCLBUTTONDBLCLK || (m.Msg == WM_CLOSE && !Closing)) { BeginInvoke(new Action(() => ShowGame?.Invoke(this, EventArgs.Empty))); return; } // Alt+F4 brings the game back too

                base.WndProc(ref m);
            }

            private new bool Closing;

            public new void Close()
            {
                Closing = true;
                base.Close();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                string Name = !AccountManager.General.Get<bool>("HideUsernames") ? Account.Username : string.IsNullOrEmpty(Account.Alias) ? "Roblox" : Account.Alias;
                const TextFormatFlags Flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int Middle = ClientSize.Height / 2;

                using (Font Large = new Font(Font.FontFamily, Font.SizeInPoints * 1.6f))
                    TextRenderer.DrawText(e.Graphics, Name, Large, new Rectangle(0, 0, ClientSize.Width, Middle), Color.FromArgb(0xC8, 0xC8, 0xC8), Flags | TextFormatFlags.Bottom);

                TextRenderer.DrawText(e.Graphics, "Double-click to show the game", Font, new Rectangle(0, Middle, ClientSize.Width, ClientSize.Height - Middle), Color.FromArgb(0x8C, 0x8C, 0x8C), Flags | TextFormatFlags.Top);
            }
        }

        #region Windows

        private const int SW_SHOWMINIMIZED = 2, SW_SHOWMAXIMIZED = 3, SW_SHOWNOACTIVATE = 4, SW_SHOWMINNOACTIVE = 7;
        private const int WPF_RESTORETOMAXIMIZED = 2;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOSENDCHANGING = 0x400, SWP_ASYNCWINDOWPOS = 0x4000;

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT
        {
            public int length, flags, showCmd, MinX, MinY, MaxX, MaxY, Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);

        #endregion
    }
}
