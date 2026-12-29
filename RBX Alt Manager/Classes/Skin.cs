using BrightIdeasSoftware;
using FastColoredTextBoxNS;
using RBX_Alt_Manager.Forms;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RBX_Alt_Manager.Classes
{
    /// <summary>
    /// Draws every window with the colors of the current theme. Controls keep their position and behavior, only their looks change.
    /// </summary>
    public static class Skin
    {
        private class State
        {
            public bool Ready, Hover, Down, Primary, IsField;
            public string Icon, Placeholder, EmptyText;
            public Func<Color> IconColor;
            public Size Inset;
            public PaintHook Hook;
        }

        private static readonly ConditionalWeakTable<Control, State> States = new ConditionalWeakTable<Control, State>();
        private static readonly string IconFont = new InstalledFontCollection().Families.Select(Family => Family.Name).FirstOrDefault(Name => Name == "Segoe Fluent Icons" || Name == "Segoe MDL2 Assets"); // Windows 10 and up

        public static bool HasIcons => IconFont != null;

        #region Colors

        public static bool IsDark => ThemeEditor.FormsBackground.GetBrightness() < 0.5;
        public static Color Muted => Readable(ThemeEditor.FormsForeground.Lerp(ThemeEditor.FormsBackground, 0.3f), ThemeEditor.FormsBackground);
        public static Color Good => IsDark ? Color.FromArgb(0x7F, 0xD6, 0xA4) : Color.FromArgb(0x17, 0x63, 0x3C);
        public static Color Bad => IsDark ? Color.FromArgb(0xFF, 0x9C, 0x94) : Color.FromArgb(0xA3, 0x26, 0x2A);

        public static Color On(Color Background) => Contrast(Color.White, Background) >= 4.5 ? Color.White : Color.FromArgb(0x2E, 0x21, 0x00);

        /// <summary>
        /// Custom themes can have any combination of colors, this falls back to black or white if the text couldn't be read.
        /// </summary>
        public static Color Readable(Color Text, Color Background) =>
            Contrast(Text, Background) >= 4.5 ? Text : (Contrast(Color.White, Background) > Contrast(Color.Black, Background) ? Color.White : Color.Black);

        public static double Contrast(Color A, Color B)
        {
            double Luminance(Color C)
            {
                double Channel(byte V) { double S = V / 255d; return S <= 0.03928 ? S / 12.92 : Math.Pow((S + 0.055) / 1.055, 2.4); }

                return 0.2126 * Channel(C.R) + 0.7152 * Channel(C.G) + 0.0722 * Channel(C.B);
            }

            double L1 = Luminance(A), L2 = Luminance(B);

            return (Math.Max(L1, L2) + 0.05) / (Math.Min(L1, L2) + 0.05);
        }

        #endregion

        #region Options

        private static State Get(Control Control) => States.GetValue(Control, C => new State());

        public static int Scaled(float Value) => (int)Math.Round(Value * Program.Scale);

        /// <summary>The one button of a window that does what the window is for</summary>
        public static void SetPrimary(params Button[] Buttons) { foreach (Button Button in Buttons) Get(Button).Primary = true; }

        /// <summary>Replaces the image of a Button or PictureBox with a Windows icon, does nothing if Windows doesn't have them</summary>
        public static void SetIcon(Control Control, string Icon, string Name, ToolTip Tip, string Text, Func<Color> IconColor = null)
        {
            Control.AccessibleName = Name;
            Tip?.SetToolTip(Control, Text);

            if (!HasIcons || Icon == null) return;

            State State = Get(Control);
            State.Icon = Icon;
            State.IconColor = IconColor;
        }

        /// <summary>None of the menus have images, this removes the empty space where they'd be</summary>
        public static void RemoveImageMargin(params ToolStripDropDownMenu[] Menus)
        {
            foreach (ToolStripDropDownMenu Menu in Menus)
            {
                Menu.ShowImageMargin = false;

                foreach (ToolStripMenuItem Item in Menu.Items.OfType<ToolStripMenuItem>())
                    if (Item.HasDropDownItems) RemoveImageMargin((ToolStripDropDownMenu)Item.DropDown);
            }
        }

        public static void SetPlaceholder(TextBoxBase Box, string Text)
        {
            Get(Box).Placeholder = Text;
            Box.AccessibleName = Text;
            Box.Invalidate();
        }

        /// <summary>Shown in the middle of a panel that has nothing in it</summary>
        public static void SetEmptyText(Panel Panel, string Text)
        {
            State State = Get(Panel);

            if (State.EmptyText == null)
            {
                Panel.Paint += (s, e) =>
                {
                    if (Panel.Controls.Count > 0) return;

                    TextRenderer.DrawText(e.Graphics, State.EmptyText, Panel.Font, Rectangle.Inflate(Panel.ClientRectangle, -Scaled(24), -Scaled(12)), Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                };
                Panel.ControlAdded += (s, e) => Panel.Invalidate();
                Panel.ControlRemoved += (s, e) => Panel.Invalidate();
                Panel.Resize += (s, e) => Panel.Invalidate();
            }

            State.EmptyText = Text;
        }

        #endregion

        #region Applying

        public static void Apply(Form Form)
        {
            if (!(ToolStripManager.Renderer is MenuRenderer)) ToolStripManager.Renderer = new MenuRenderer();

            AccountManager.SetDarkBar(Form.Handle);

            Form.BackColor = ThemeEditor.FormsBackground;
            Form.ForeColor = ThemeEditor.FormsForeground;

            Apply(Form.Controls);
            Form.Invalidate(true);
        }

        public static void Apply(Control.ControlCollection Controls)
        {
            Controls.Owner.SuspendLayout(); // Lay out everything once instead of after every change

            try { ApplyEach(Controls); }
            finally { Controls.Owner.ResumeLayout(true); }
        }

        private static void ApplyEach(Control.ControlCollection Controls)
        {
            foreach (Control Control in Controls.Cast<Control>().ToArray())
            {
                State State = Get(Control);
                bool First = !State.Ready;

                State.Ready = true;

                switch (Control)
                {
                    case Button Button: ApplyButton(Button, State, First); break;
                    case CheckBox CheckBox: ApplyCheckBox(CheckBox, First); break;
                    case FastColoredTextBox Code: ApplyCode(Code, First); break;
                    case TextBoxBase Box: ApplyTextBox(Box, State, First); break;
                    case NumericUpDown Number: ApplyNumber(Number, First); break;
                    case ComboBox Combo: ApplyCombo(Combo, State, First); break;
                    case ObjectListView List: ApplyList(List, State, First); break;
                    case ListBox ListBox: ApplyListBox(ListBox, First); break;

                    case PictureBox Picture when State.Icon != null:
                        if (First)
                        {
                            Picture.Image = null;
                            Picture.Paint += (s, e) => { e.Graphics.Clear(BackOf(Picture)); DrawIcon(e.Graphics, State, Picture.ClientRectangle, ThemeEditor.FormsForeground); };
                        }

                        Picture.Invalidate();
                        break;

                    case PictureBox Picture:
                        Picture.BackColor = Color.Transparent;
                        break;

                    case Label Label:
                        Label.BackColor = ThemeEditor.LabelTransparent ? Color.Transparent : ThemeEditor.LabelBackground;
                        Label.ForeColor = ThemeEditor.LabelForeground;
                        break;

                    case ProgressBar Bar:
                        Bar.BackColor = ThemeEditor.TextBoxesBackground;
                        break;

                    case TabPage Page:
                        Page.UseVisualStyleBackColor = false;
                        Page.BackColor = ThemeEditor.FormsBackground;
                        Page.ForeColor = ThemeEditor.FormsForeground;
                        Apply(Page.Controls);
                        break;

                    default:
                        if (First && Control is Panel Panel && Panel.BorderStyle == BorderStyle.FixedSingle)
                        {
                            Panel.BorderStyle = BorderStyle.None;
                            MakeField(Panel, new Size(1, 1));
                        }

                        if (Control is ScrollableControl Scrollable && Scrollable.AutoScroll) SetScrollbars(Scrollable, First);

                        Apply(Control.Controls);
                        break;
                }
            }
        }

        #endregion

        #region Drawing helpers

        private static Color BackOf(Control Control)
        {
            Control Parent = Control.Parent;

            while (Parent != null && Parent.BackColor.A < 255) Parent = Parent.Parent;

            return Parent?.BackColor ?? ThemeEditor.FormsBackground;
        }

        private static GraphicsPath Rounded(Rectangle R, int Radius)
        {
            GraphicsPath Path = new GraphicsPath();
            int D = Math.Min(Radius * 2, Math.Min(R.Width, R.Height));

            if (D <= 1) { Path.AddRectangle(R); return Path; }

            Path.AddArc(R.Left, R.Top, D, D, 180, 90);
            Path.AddArc(R.Right - D, R.Top, D, D, 270, 90);
            Path.AddArc(R.Right - D, R.Bottom - D, D, D, 0, 90);
            Path.AddArc(R.Left, R.Bottom - D, D, D, 90, 90);
            Path.CloseFigure();

            return Path;
        }

        public static void FillBox(Graphics G, Rectangle R, Color Fill, Color Border, float Radius = 5f)
        {
            SmoothingMode Old = G.SmoothingMode;
            G.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath Path = Rounded(R, ThemeEditor.ButtonStyle == FlatStyle.Flat ? 0 : Scaled(Radius)))
            using (Brush Brush = new SolidBrush(Fill))
            using (Pen Pen = new Pen(Border))
            {
                G.FillPath(Brush, Path);
                G.DrawPath(Pen, Path);
            }

            G.SmoothingMode = Old;
        }

        private static void DrawChevron(Graphics G, Rectangle R, Color Color, bool Up = false)
        {
            SmoothingMode Old = G.SmoothingMode;
            G.SmoothingMode = SmoothingMode.AntiAlias;

            float W = 3.5f * Program.Scale, H = (Up ? -1.75f : 1.75f) * Program.Scale, X = R.Left + R.Width / 2f, Y = R.Top + R.Height / 2f;

            using (Pen Pen = new Pen(Color, 1.4f * Program.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                G.DrawLines(Pen, new[] { new PointF(X - W, Y - H), new PointF(X, Y + H), new PointF(X + W, Y - H) });

            G.SmoothingMode = Old;
        }

        private static void DrawIcon(Graphics G, State State, Rectangle R, Color Color)
        {
            using (Font Font = new Font(IconFont, Math.Min(Scaled(16), Math.Min(R.Width, R.Height)) * 0.95f, GraphicsUnit.Pixel))
                TextRenderer.DrawText(G, State.Icon, Font, R, State.IconColor?.Invoke() ?? Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoClipping);
        }

        private static void TrackMouse(Control Control, State State)
        {
            Control.MouseEnter += (s, e) => { State.Hover = true; Control.Invalidate(); };
            Control.MouseLeave += (s, e) => { State.Hover = State.Down = false; Control.Invalidate(); };
            Control.MouseDown += (s, e) => { State.Down = e.Button == MouseButtons.Left; Control.Invalidate(); };
            Control.MouseUp += (s, e) => { State.Down = false; Control.Invalidate(); };
        }

        #endregion

        #region Buttons

        private static void ApplyButton(Button Button, State State, bool First)
        {
            Button.FlatStyle = ThemeEditor.ButtonStyle;
            Button.FlatAppearance.BorderColor = ThemeEditor.ButtonsBorder;
            Button.BackColor = State.Primary ? ThemeEditor.Accent : ThemeEditor.ButtonsBackground;
            Button.ForeColor = State.Primary ? On(ThemeEditor.Accent) : ThemeEditor.ButtonsForeground;

            if (State.Icon == null && ThemeEditor.LightImages && Button.Image != null && Button.GetLuminance(out float L) && L < 0.3) Button.ColorImage(255, 255, 255);

            if (!First) return;

            TrackMouse(Button, State);

            Button.Paint += (s, e) =>
            {
                if (Button.FlatStyle != FlatStyle.Flat && Button.FlatStyle != FlatStyle.Popup) return; // The other styles are drawn by windows

                Color Back = BackOf(Button), Text = Button.ForeColor, Fill = Button.BackColor;

                if (!Button.Enabled) { Fill = Fill.Lerp(Back, 0.6f); Text = Text.Lerp(Fill, 0.5f); }
                else if (State.Down) Fill = Fill.Lerp(Text, 0.22f);
                else if (State.Hover) Fill = Fill.Lerp(Text, 0.12f);

                Rectangle R = new Rectangle(0, 0, Button.Width - 1, Button.Height - 1);

                e.Graphics.Clear(Back);
                FillBox(e.Graphics, R, Fill, Button.Focused ? (State.Primary ? ThemeEditor.FormsForeground : ThemeEditor.Accent) : (State.Primary ? Fill : ThemeEditor.ButtonsBorder));

                if (State.Icon != null)
                    DrawIcon(e.Graphics, State, Button.ClientRectangle, Text);
                else if (Button.Image != null)
                    e.Graphics.DrawImage(Button.Image, (Button.Width - Button.Image.Width) / 2, (Button.Height - Button.Image.Height) / 2, Button.Image.Width, Button.Image.Height);
                else
                {
                    Rectangle TextArea = Button.ClientRectangle;

                    if (Button is MenuButton Menu && Menu.Menu != null) TextArea.Width -= Scaled(16);

                    TextRenderer.DrawText(e.Graphics, Button.Text, Button.Font, TextArea, Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            };
        }

        private static void ApplyCheckBox(CheckBox CheckBox, bool First)
        {
            CheckBox.ForeColor = ThemeEditor.FormsForeground;

            if (!First) return;

            State State = Get(CheckBox);
            TrackMouse(CheckBox, State);

            CheckBox.Paint += (s, e) =>
            {
                Color Back = BackOf(CheckBox), Text = CheckBox.Enabled ? CheckBox.ForeColor : CheckBox.ForeColor.Lerp(Back, 0.5f);
                int Size = Math.Min(Scaled(14), CheckBox.Height - 1);
                bool On = CheckBox.CheckState != CheckState.Unchecked;
                Rectangle Box = new Rectangle(0, (CheckBox.Height - Size) / 2, Size - 1, Size - 1);
                Color Fill = On ? ThemeEditor.Accent : ThemeEditor.TextBoxesBackground;

                if (!CheckBox.Enabled) Fill = Fill.Lerp(Back, 0.6f);
                else if (State.Hover) Fill = Fill.Lerp(ThemeEditor.FormsForeground, 0.12f);

                e.Graphics.Clear(Back);
                FillBox(e.Graphics, Box, Fill, CheckBox.Focused || State.Hover ? ThemeEditor.FormsForeground : (On ? Fill : Muted), 3f);

                if (On)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                    using (Pen Pen = new Pen(Skin.On(ThemeEditor.Accent), 1.7f * Program.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        PointF At(float X, float Y) => new PointF(Box.Left + Box.Width * X, Box.Top + Box.Height * Y);

                        if (CheckBox.CheckState == CheckState.Indeterminate)
                            e.Graphics.DrawLine(Pen, At(0.25f, 0.5f), At(0.75f, 0.5f));
                        else
                            e.Graphics.DrawLines(Pen, new[] { At(0.23f, 0.52f), At(0.43f, 0.72f), At(0.78f, 0.3f) });
                    }
                }

                TextRenderer.DrawText(e.Graphics, CheckBox.Text, CheckBox.Font, new Rectangle(Size + Scaled(4), 0, CheckBox.Width, CheckBox.Height), Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            };
        }

        #endregion

        #region Fields

        /// <summary>
        /// Text boxes can't have rounded corners or padding, so the border is drawn by the parent and the control is placed inside of it.
        /// </summary>
        private static void MakeField(Control Control, Size Inset)
        {
            State State = Get(Control);
            State.IsField = true;
            State.Inset = Inset;

            if (Control.Parent is FlowLayoutPanel || Control.Parent is TableLayoutPanel)
            {
                Padding Old = Control.Margin;
                Control.Margin = new Padding(Old.Left + Inset.Width, Old.Top + Inset.Height, Old.Right + Inset.Width, Old.Bottom + Inset.Height);
                Control.Size = new Size(Control.Width - Inset.Width * 2, Control.Height - Inset.Height * 2);
            }
            else if (Control.Dock == DockStyle.None)
                Control.Bounds = Rectangle.Inflate(Control.Bounds, -Inset.Width, -Inset.Height);

            void Redraw(object s, EventArgs e) => Control.Parent?.Invalidate();

            Control.Enter += Redraw;
            Control.Leave += Redraw;
            Control.Move += Redraw;
            Control.Resize += Redraw;
            Control.VisibleChanged += Redraw;

            State Parent = Get(Control.Parent);

            if (Parent.Hook != null) return; // The parent already draws fields

            Parent.Hook = new PaintHook();
            Control.Parent.Paint += (s, e) =>
            {
                foreach (Control Child in ((Control)s).Controls)
                    if (Child.Visible && States.TryGetValue(Child, out State Field) && Field.IsField)
                    {
                        Rectangle R = Rectangle.Inflate(Child.Bounds, Field.Inset.Width, Field.Inset.Height);

                        FillBox(e.Graphics, new Rectangle(R.X, R.Y, R.Width - 1, R.Height - 1), Child.BackColor, Child.ContainsFocus && !(Child is ObjectListView) ? ThemeEditor.Accent : ThemeEditor.TextBoxesBorder);
                    }
            };
        }

        private static void ApplyTextBox(TextBoxBase Box, State State, bool First)
        {
            Box.BackColor = ThemeEditor.TextBoxesBackground;
            Box.ForeColor = ThemeEditor.TextBoxesForeground;

            if (!First) return;

            bool HadBorder = Box.BorderStyle != BorderStyle.None;
            int OldHeight = Box.Height;

            Box.BorderStyle = BorderStyle.None;

            if (HadBorder && Box.Dock == DockStyle.None)
            {
                if (Box.Multiline)
                    MakeField(Box, new Size(Scaled(7), Scaled(5)));
                else
                {
                    Box.AutoSize = false;
                    Box.Height = OldHeight;
                    MakeField(Box, new Size(Scaled(7), Math.Max(2, (OldHeight - Box.PreferredHeight) / 2)));
                }
            }

            State.Hook = new PaintHook
            {
                Painted = () =>
                {
                    if (string.IsNullOrEmpty(State.Placeholder) || Box.TextLength > 0) return;

                    using (Graphics G = Graphics.FromHwnd(Box.Handle))
                        TextRenderer.DrawText(G, State.Placeholder, Box.Font, Box.ClientRectangle, Readable(ThemeEditor.TextBoxesForeground.Lerp(ThemeEditor.TextBoxesBackground, 0.35f), ThemeEditor.TextBoxesBackground), Box.BackColor, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | (Box.Multiline ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine));
                }
            };
            State.Hook.Attach(Box);
            Box.TextChanged += (s, e) => { if (Box.TextLength == 0) Box.Invalidate(); };
        }

        private static void ApplyNumber(NumericUpDown Number, bool First)
        {
            Number.BackColor = ThemeEditor.TextBoxesBackground;
            Number.ForeColor = ThemeEditor.TextBoxesForeground;

            if (!First) return;

            int OldHeight = Number.Height;

            Number.BorderStyle = BorderStyle.None;
            MakeField(Number, new Size(Scaled(4), Math.Max(1, (OldHeight - Number.Height) / 2)));

            Control Arrows = Number.Controls[0];

            Arrows.Paint += (s, e) =>
            {
                Color Color = Number.Enabled ? Number.ForeColor : Number.ForeColor.Lerp(Number.BackColor, 0.5f);
                int Half = Arrows.Height / 2;

                e.Graphics.Clear(Number.BackColor);
                DrawChevron(e.Graphics, new Rectangle(0, 0, Arrows.Width, Half), Color, true);
                DrawChevron(e.Graphics, new Rectangle(0, Half, Arrows.Width, Half), Color);
            };
        }

        private static void DrawListItem(ListControl Control, DrawItemEventArgs e, string Text)
        {
            bool Selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            Color Back = Selected ? ThemeEditor.Selection : Control.BackColor;

            using (Brush Brush = new SolidBrush(Back)) e.Graphics.FillRectangle(Brush, e.Bounds);

            Color Color = Readable(Control.ForeColor, Back);

            TextRenderer.DrawText(e.Graphics, Text, Control.Font, Rectangle.Inflate(e.Bounds, -Scaled(3), 0), Control.Enabled ? Color : Color.Lerp(Back, 0.5f), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private static void ApplyCombo(ComboBox Combo, State State, bool First)
        {
            Combo.BackColor = ThemeEditor.TextBoxesBackground;
            Combo.ForeColor = ThemeEditor.TextBoxesForeground;

            if (!First) return;

            Combo.FlatStyle = FlatStyle.Flat;
            Combo.DrawMode = DrawMode.OwnerDrawFixed;
            Combo.ItemHeight = Combo.Font.Height + Scaled(3);
            Combo.DrawItem += (s, e) => DrawListItem(Combo, e, e.Index < 0 ? Combo.Text : Combo.GetItemText(Combo.Items[e.Index]));

            State.Hook = new PaintHook
            {
                Painted = () =>
                {
                    using (Graphics G = Graphics.FromHwnd(Combo.Handle))
                    using (Brush Brush = new SolidBrush(Combo.BackColor))
                    using (Pen Pen = new Pen(Combo.Focused ? ThemeEditor.Accent : ThemeEditor.TextBoxesBorder))
                    using (Pen Inner = new Pen(Combo.BackColor))
                    {
                        int Arrow = SystemInformation.VerticalScrollBarWidth + 2;
                        Rectangle R = new Rectangle(Combo.Width - Arrow, 1, Arrow - 1, Combo.Height - 2);

                        G.FillRectangle(Brush, R);
                        DrawChevron(G, R, Combo.ForeColor);
                        G.DrawRectangle(Inner, 1, 1, Combo.Width - 3, Combo.Height - 3);
                        G.DrawRectangle(Pen, 0, 0, Combo.Width - 1, Combo.Height - 1);
                    }
                }
            };
            State.Hook.Attach(Combo);
        }

        private static void ApplyListBox(ListBox ListBox, bool First)
        {
            ListBox.BackColor = ThemeEditor.TextBoxesBackground;
            ListBox.ForeColor = ThemeEditor.TextBoxesForeground;

            if (!First) return;

            SetScrollbars(ListBox, true);

            ListBox.BorderStyle = BorderStyle.None;
            ListBox.DrawMode = DrawMode.OwnerDrawFixed;
            ListBox.ItemHeight = ListBox.Font.Height + Scaled(6);
            ListBox.DrawItem += (s, e) => { if (e.Index >= 0) DrawListItem(ListBox, e, ListBox.GetItemText(ListBox.Items[e.Index])); };
            MakeField(ListBox, new Size(Scaled(4), Scaled(4)));
        }

        private static void ApplyCode(FastColoredTextBox Code, bool First)
        {
            Code.BackColor = ThemeEditor.TextBoxesBackground;
            Code.PaddingBackColor = ThemeEditor.TextBoxesBackground;
            Code.IndentBackColor = ThemeEditor.ButtonsBackground;
            Code.ServiceLinesColor = ThemeEditor.TextBoxesBorder;
            Code.ForeColor = ThemeEditor.TextBoxesForeground;
            Code.CaretColor = ThemeEditor.TextBoxesForeground;
            Code.LineNumberColor = Muted;
            SetScrollbars(Code, First);

            Code.Range.ClearStyle(StyleIndex.All);
            Code.ClearStylesBuffer();

            if (ThemeEditor.TextBoxesBackground.GetBrightness() >= 0.5)
            {
                Code.SyntaxHighlighter.StringStyle = Code.SyntaxHighlighter.CommentStyle = Code.SyntaxHighlighter.NumberStyle = Code.SyntaxHighlighter.KeywordStyle = Code.SyntaxHighlighter.FunctionsStyle = null;
                Code.SyntaxHighlighter.InitStyleSchema(Code.Language);
                Code.OnTextChanged();

                return;
            }

            TextStyle Style(int Rgb) => new TextStyle(new SolidBrush(Color.FromArgb(unchecked((int)0xFF000000) | Rgb)), null, FontStyle.Regular); // The default colors are made for a white background

            Code.SyntaxHighlighter.InitStyleSchema(Code.Language);
            Code.SyntaxHighlighter.StringStyle = Style(0xF2B28A);
            Code.SyntaxHighlighter.CommentStyle = Style(0x8FC79A);
            Code.SyntaxHighlighter.NumberStyle = Style(0xE0A8E8);
            Code.SyntaxHighlighter.KeywordStyle = Style(0x8FBCFF);
            Code.SyntaxHighlighter.FunctionsStyle = Style(0xFFD98A);
            Code.OnTextChanged();
        }

        #endregion

        #region Lists

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string AppName, string IdList);

        private static void SetScrollbars(Control Control, bool First)
        {
            void Set() { try { SetWindowTheme(Control.Handle, IsDark ? "DarkMode_Explorer" : null, null); } catch { } } // Older windows versions ignore this

            Set();

            if (First) Control.HandleCreated += (s, e) => Set();
        }

        private static void ApplyList(ObjectListView List, State State, bool First)
        {
            List.BackColor = ThemeEditor.AccountBackground;
            List.ForeColor = ThemeEditor.AccountForeground;
            List.SelectedBackColor = List.UnfocusedSelectedBackColor = ThemeEditor.Selection;
            List.SelectedForeColor = List.UnfocusedSelectedForeColor = Readable(ThemeEditor.AccountForeground, ThemeEditor.Selection);

            HeaderFormatStyle Header = new HeaderFormatStyle();
            Header.SetBackColor(ThemeEditor.ButtonsBackground);
            Header.SetForeColor(Readable(ThemeEditor.ButtonsForeground.Lerp(ThemeEditor.ButtonsBackground, 0.3f), ThemeEditor.ButtonsBackground));
            List.HeaderUsesThemes = false;
            List.HeaderFormatStyle = Header;

            if (List.EmptyListMsgOverlay is TextOverlay Overlay)
            {
                Overlay.BackColor = Color.Empty;
                Overlay.BorderWidth = 0;
                Overlay.TextColor = Muted;
                Overlay.Font = List.Font;
            }

            (State.Hook as GroupHook)?.UpdateTheme(true);

            if (!First) return;

            List.GridLines = false;

            if (List.RowHeight < Scaled(24)) List.RowHeight = Scaled(24);

            if (List.Dock == DockStyle.None && List.BorderStyle != BorderStyle.None)
            {
                List.BorderStyle = BorderStyle.None;
                MakeField(List, new Size(Scaled(2), Scaled(2)));
            }

            GroupHook Hook = new GroupHook(List);
            State.Hook = Hook;
            Hook.Attach(List);
            Hook.UpdateTheme(true);

            // The part of the header without a column isn't drawn, and would be white
            PaintHook HeaderHook = new PaintHook
            {
                Painted = () =>
                {
                    IntPtr Handle = List.HeaderControl.Handle;
                    int Left = List.Columns.Cast<ColumnHeader>().Sum(Column => Column.Width);

                    if (Left >= List.ClientSize.Width) return;

                    using (Graphics G = Graphics.FromHwnd(Handle))
                    using (Brush Brush = new SolidBrush(ThemeEditor.ButtonsBackground))
                        G.FillRectangle(Brush, Left, 0, List.ClientSize.Width - Left, G.VisibleClipBounds.Height);
                }
            };

            void AttachHeader() { if (List.HeaderControl != null && List.HeaderControl.Handle != IntPtr.Zero && HeaderHook.Handle != List.HeaderControl.Handle) { HeaderHook.ReleaseHandle(); HeaderHook.AssignHandle(List.HeaderControl.Handle); } }

            if (List.IsHandleCreated) AttachHeader();

            List.HandleCreated += (s, e) => List.BeginInvoke((Action)AttachHeader);
        }

        /// <summary>
        /// Windows always draws group titles dark blue, which can't be read on a dark background.
        /// </summary>
        private class GroupHook : PaintHook
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct RECT { public int Left, Top, Right, Bottom; }

            [StructLayout(LayoutKind.Sequential)]
            private struct NMHDR { public IntPtr hwndFrom, idFrom; public int code; }

            [StructLayout(LayoutKind.Sequential)]
            private struct NMLVCUSTOMDRAW
            {
                public NMHDR hdr;
                public int dwDrawStage;
                public IntPtr hdc;
                public RECT rc;
                public IntPtr dwItemSpec;
                public int uItemState;
                public IntPtr lItemlParam;
                public int clrText, clrTextBk, iSubItem, dwItemType;
            }

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, ref RECT lParam);
            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

            const int WM_REFLECT_NOTIFY = 0x204E, NM_CUSTOMDRAW = -12, CDDS_PREPAINT = 1, CDRF_SKIPDEFAULT = 4, LVCDI_GROUP = 1;
            const int LVM_GETGROUPSTATE = 0x105C, LVM_GETGROUPRECT = 0x1062, LVGS_COLLAPSED = 1, LVGGR_HEADER = 1;

            [DllImport("user32.dll")]
            private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

            private readonly ObjectListView List;
            private bool HadScrollbar;

            public GroupHook(ObjectListView List)
            {
                this.List = List;

                Painted = () => { UpdateTheme(false); if (HadScrollbar && IsDark) HideColumnLines(); };
                List.HandleCreated += (s, e) => UpdateTheme(true);
            }

            private void HideColumnLines()
            {
                using (Graphics G = Graphics.FromHwnd(List.Handle))
                using (Brush Brush = new SolidBrush(List.BackColor))
                {
                    int Height = List.ClientSize.Height;

                    for (int Y = 0; Y < Height;) // There can be hundreds of accounts, only look for the ones on screen
                    {
                        Rectangle Row = List.GetItemAt(Scaled(5), Y)?.Bounds ?? Rectangle.Empty;

                        if (!Row.IsEmpty) G.ExcludeClip(Row);

                        Y = Row.Bottom > Y ? Row.Bottom : Y + 4;
                    }

                    foreach (OLVGroup Group in List.OLVGroups ?? Enumerable.Empty<OLVGroup>())
                    {
                        RECT R = new RECT { Top = LVGGR_HEADER };

                        if (SendMessage(List.Handle, LVM_GETGROUPRECT, (IntPtr)Group.GroupId, ref R) != IntPtr.Zero) G.ExcludeClip(Rectangle.FromLTRB(R.Left, R.Top, R.Right, R.Bottom));
                    }

                    int X = 0, Top = List.HeaderStyle == ColumnHeaderStyle.None ? 0 : List.HeaderControl.ClientRectangle.Height;

                    foreach (ColumnHeader Column in List.Columns)
                    {
                        X += Column.Width;
                        G.FillRectangle(Brush, X - 2, Top, 3, Height - Top);
                    }
                }
            }

            /// <summary>
            /// The theme with a dark scrollbar also draws lines between columns, only use it if there is a scrollbar.
            /// </summary>
            public void UpdateTheme(bool Force)
            {
                if (!List.IsHandleCreated) return;

                bool HasScrollbar = (GetWindowLong(List.Handle, -16) & 0x200000 /* WS_VSCROLL */) != 0;

                if (HasScrollbar == HadScrollbar && !Force) return;

                HadScrollbar = HasScrollbar;

                List.BeginInvoke((Action)(() => { try { SetWindowTheme(List.Handle, IsDark ? (HasScrollbar ? "DarkMode_Explorer" : "DarkMode_CFD") : null, null); } catch { } }));
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_REFLECT_NOTIFY && Marshal.ReadInt32(m.LParam, IntPtr.Size * 2) == NM_CUSTOMDRAW)
                {
                    NMLVCUSTOMDRAW Draw = Marshal.PtrToStructure<NMLVCUSTOMDRAW>(m.LParam);

                    if (Draw.dwItemType == LVCDI_GROUP && Draw.dwDrawStage == CDDS_PREPAINT && List.OLVGroups?.FirstOrDefault(Group => Group.GroupId == Draw.dwItemSpec.ToInt32()) is OLVGroup Group)
                    {
                        RECT R = new RECT { Top = LVGGR_HEADER };
                        SendMessage(m.HWnd, LVM_GETGROUPRECT, Draw.dwItemSpec, ref R);

                        bool Collapsed = (SendMessage(m.HWnd, LVM_GETGROUPSTATE, Draw.dwItemSpec, (IntPtr)LVGS_COLLAPSED).ToInt32() & LVGS_COLLAPSED) != 0;

                        using (Graphics G = Graphics.FromHdc(Draw.hdc))
                            DrawGroup(G, Rectangle.FromLTRB(R.Left, R.Top, R.Right, R.Bottom), Group, Collapsed);

                        m.Result = (IntPtr)CDRF_SKIPDEFAULT;

                        return;
                    }
                }

                base.WndProc(ref m);
            }

            private void DrawGroup(Graphics G, Rectangle R, OLVGroup Group, bool Collapsed)
            {
                using (Brush Brush = new SolidBrush(List.BackColor)) G.FillRectangle(Brush, R);

                Color Color = Contrast(ThemeEditor.Accent, List.BackColor) >= 4.5 ? ThemeEditor.Accent : ThemeEditor.AccountForeground;
                Rectangle Title = new Rectangle(R.Left + Scaled(8), R.Top, R.Width - Scaled(40), R.Height);

                using (Font Bold = new Font(List.Font, FontStyle.Bold))
                {
                    const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                    int Width = TextRenderer.MeasureText(G, Group.Header, Bold, Title.Size, Flags).Width;

                    TextRenderer.DrawText(G, Group.Header, Bold, Title, Color, Flags);
                    TextRenderer.DrawText(G, Group.Items.Count.ToString(), List.Font, new Rectangle(Title.Left + Width + Scaled(6), Title.Top, Math.Max(0, Title.Width - Width - Scaled(6)), Title.Height), Readable(ThemeEditor.AccountForeground.Lerp(List.BackColor, 0.35f), List.BackColor), Flags);
                }

                DrawChevron(G, new Rectangle(R.Right - Scaled(24), R.Top, Scaled(16), R.Height), Color, !Collapsed);
            }
        }

        #endregion

        /// <summary>
        /// Draws on top of controls that don't have a Paint event because windows draws them.
        /// </summary>
        private class PaintHook : NativeWindow
        {
            public Action Painted;

            public void Attach(Control Control)
            {
                if (Control.IsHandleCreated) AssignHandle(Control.Handle);

                Control.HandleCreated += (s, e) => { if (Handle != Control.Handle) { ReleaseHandle(); AssignHandle(Control.Handle); } };
                Control.HandleDestroyed += (s, e) => ReleaseHandle();
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if (m.Msg == 0xF /* WM_PAINT */) Painted?.Invoke();
            }
        }

        private class MenuRenderer : ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColors()) => RoundedEdges = false;

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                Color Back = e.Item.Selected && e.Item.Enabled ? ThemeEditor.Selection : ThemeEditor.ButtonsBackground;

                e.TextColor = Readable(ThemeEditor.ButtonsForeground, Back);

                if (!e.Item.Enabled) e.TextColor = e.TextColor.Lerp(Back, 0.5f);

                base.OnRenderItemText(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = ThemeEditor.ButtonsForeground;
                base.OnRenderArrow(e);
            }
        }

        private class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => ThemeEditor.ButtonsBackground;
            public override Color ImageMarginGradientBegin => ThemeEditor.ButtonsBackground;
            public override Color ImageMarginGradientMiddle => ThemeEditor.ButtonsBackground;
            public override Color ImageMarginGradientEnd => ThemeEditor.ButtonsBackground;
            public override Color MenuBorder => ThemeEditor.ButtonsBorder;
            public override Color MenuItemBorder => ThemeEditor.Selection;
            public override Color MenuItemSelected => ThemeEditor.Selection;
            public override Color MenuItemSelectedGradientBegin => ThemeEditor.Selection;
            public override Color MenuItemSelectedGradientEnd => ThemeEditor.Selection;
            public override Color SeparatorDark => ThemeEditor.ButtonsBorder;
            public override Color SeparatorLight => ThemeEditor.ButtonsBorder;
        }
    }
}
