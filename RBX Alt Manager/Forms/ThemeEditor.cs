using RBX_Alt_Manager.Classes;
using FastColoredTextBoxNS;
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace RBX_Alt_Manager.Forms
{
    public partial class ThemeEditor : Form
    {
        public static Color AccountBackground = SystemColors.Control;
        public static Color AccountForeground = SystemColors.ControlText;

        public static Color ButtonsBackground = SystemColors.Control;
        public static Color ButtonsForeground = SystemColors.ControlText;
        public static Color ButtonsBorder = SystemColors.Control;
        public static FlatStyle ButtonStyle = FlatStyle.Standard;

        public static Color FormsBackground = SystemColors.Control;
        public static Color FormsForeground = SystemColors.ControlText;
        public static bool UseDarkTopBar = true;
        public static bool ShowHeaders = true;

        public static Color TextBoxesBackground = SystemColors.Control;
        public static Color TextBoxesForeground = SystemColors.ControlText;
        public static Color TextBoxesBorder = Color.FromArgb(0x7A7A7A);

        public static Color LabelBackground = SystemColors.Control;
        public static Color LabelForeground = SystemColors.ControlText;
        public static bool LabelTransparent = true;
        
        public static bool LightImages = false;

        public static Color Accent = Color.FromArgb(0xFF, 0xC9, 0x4A);
        public static Color Selection = Color.FromArgb(0x35, 0x53, 0x8C);
        // public static bool UseNormalTabControls = false;

        public static string ToHexString(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        private static IniFile ThemeIni;
        private static IniSection Theme;

        public ThemeEditor()
        {
            AccountManager.SetDarkBar(Handle);

            InitializeComponent();
            this.Rescale();
        }

        public void ApplyTheme() => Skin.Apply(this);

        public static void LoadTheme()
        {
            ThemeIni ??= File.Exists(Path.Combine(Environment.CurrentDirectory, "RAMTheme.ini")) ? new IniFile("RAMTheme.ini") : new IniFile();

            Theme = ThemeIni.Section(Assembly.GetExecutingAssembly().GetName().Name);

            // Anyone who never changed the old default theme gets the new one, custom themes are kept
            if (Theme.Get("AccountsBG") == "#1E1F28" && Theme.Get("ButtonsBG") == "#292929" && Theme.Get("FormsBG") == "#292929" && Theme.Get("TextBoxesBG") == "#3A3A3A")
            {
                UsePreset(true);
                SaveTheme();

                return;
            }

            // bool.TryParse(Theme.Get("DisableCustomTabs"), out UseNormalTabControls);

            // if (!Theme.Exists("DisableCustomTabs")) { Theme.Set("DisableCustomTabs", "false"); ThemeIni.Save("RAMTheme.ini"); }

            if (Theme.Exists("AccountsBG")) AccountBackground = ColorTranslator.FromHtml(Theme.Get("AccountsBG"));
            if (Theme.Exists("AccountsFG")) AccountForeground = ColorTranslator.FromHtml(Theme.Get("AccountsFG"));

            if (Theme.Exists("ButtonsBG")) ButtonsBackground = ColorTranslator.FromHtml(Theme.Get("ButtonsBG"));
            if (Theme.Exists("ButtonsFG")) ButtonsForeground = ColorTranslator.FromHtml(Theme.Get("ButtonsFG"));
            if (Theme.Exists("ButtonsBC")) ButtonsBorder = ColorTranslator.FromHtml(Theme.Get("ButtonsBC"));
            if (Theme.Exists("ButtonStyle") && Enum.TryParse(Theme.Get("ButtonStyle"), out FlatStyle BS)) ButtonStyle = BS;

            if (Theme.Exists("FormsBG")) FormsBackground = ColorTranslator.FromHtml(Theme.Get("FormsBG"));
            if (Theme.Exists("FormsFG")) FormsForeground = ColorTranslator.FromHtml(Theme.Get("FormsFG"));
            if (Theme.Exists("DarkTopBar") && bool.TryParse(Theme.Get("DarkTopBar"), out bool DarkTopBar)) UseDarkTopBar = DarkTopBar;
            if (Theme.Exists("ShowHeaders") && bool.TryParse(Theme.Get("ShowHeaders"), out bool bShowHeaders)) ShowHeaders = bShowHeaders;

            if (Theme.Exists("TextBoxesBG")) TextBoxesBackground = ColorTranslator.FromHtml(Theme.Get("TextBoxesBG"));
            if (Theme.Exists("TextBoxesFG")) TextBoxesForeground = ColorTranslator.FromHtml(Theme.Get("TextBoxesFG"));
            if (Theme.Exists("TextBoxesBC")) TextBoxesBorder = ColorTranslator.FromHtml(Theme.Get("TextBoxesBC"));

            if (Theme.Exists("TextBoxesBG") && !Theme.Exists("LabelsTransparent")) LabelTransparent = false; // support old themes
            if (Theme.Exists("LabelsBC")) LabelBackground = ColorTranslator.FromHtml(Theme.Get("LabelsBC")); else LabelBackground = TextBoxesBackground;
            if (Theme.Exists("LabelsFC")) LabelForeground = ColorTranslator.FromHtml(Theme.Get("LabelsFC")); else LabelForeground = TextBoxesForeground;
            if (Theme.Exists("LabelsTransparent") && bool.TryParse(Theme.Get("LabelsTransparent"), out bool bLabelTransparent)) LabelTransparent = bLabelTransparent;

            if (Theme.Exists("AccentBG")) Accent = ColorTranslator.FromHtml(Theme.Get("AccentBG"));
            else if (FormsBackground.GetBrightness() >= 0.5) Accent = Color.FromArgb(0x24, 0x47, 0x8F);

            if (Theme.Exists("SelectionBG")) Selection = ColorTranslator.FromHtml(Theme.Get("SelectionBG"));
            else if (AccountBackground.GetBrightness() >= 0.5) Selection = Color.FromArgb(0xD3, 0xE0, 0xFA);

            if (!Theme.Exists("LightImages")) Theme.Set("LightImages", FormsBackground.GetBrightness() < 0.5 ? "true" : "false");
            if (bool.TryParse(Theme.Get("LightImages"), out bool bLightImages)) LightImages = bLightImages;
        }

        public static void UsePreset(bool Dark)
        {
            Color Hex(string Value) => ColorTranslator.FromHtml(Value);

            FormsBackground = Hex(Dark ? "#1C2536" : "#EDF1F8");
            ButtonsBackground = Hex(Dark ? "#253148" : "#FFFFFF");
            AccountBackground = TextBoxesBackground = Hex(Dark ? "#18202F" : "#FFFFFF");
            LabelBackground = FormsBackground;
            FormsForeground = ButtonsForeground = AccountForeground = TextBoxesForeground = LabelForeground = Hex(Dark ? "#F2F5FB" : "#18233A");
            ButtonsBorder = TextBoxesBorder = Hex(Dark ? "#3A4966" : "#B4C0D6");
            Accent = Hex(Dark ? "#FFC94A" : "#24478F");
            Selection = Hex(Dark ? "#35538C" : "#D3E0FA");
            ButtonStyle = FlatStyle.Popup;
            LabelTransparent = true;
            UseDarkTopBar = LightImages = Dark;
        }

        public static void SaveTheme()
        {
            ThemeIni ??= File.Exists(Path.Combine(Environment.CurrentDirectory, "RAMTheme.ini")) ? new IniFile("RAMTheme.ini") : new IniFile();
            Theme ??= ThemeIni.Section(Assembly.GetExecutingAssembly().GetName().Name);

            Theme.Set("AccountsBG", ToHexString(AccountBackground));
            Theme.Set("AccountsFG", ToHexString(AccountForeground));

            Theme.Set("ButtonsBG", ToHexString(ButtonsBackground));
            Theme.Set("ButtonsFG", ToHexString(ButtonsForeground));
            Theme.Set("ButtonsBC", ToHexString(ButtonsBorder));
            Theme.Set("ButtonStyle", ButtonStyle.ToString());

            Theme.Set("FormsBG", ToHexString(FormsBackground));
            Theme.Set("FormsFG", ToHexString(FormsForeground));
            Theme.Set("DarkTopBar", UseDarkTopBar.ToString());
            Theme.Set("ShowHeaders", ShowHeaders.ToString());

            Theme.Set("TextBoxesBG", ToHexString(TextBoxesBackground));
            Theme.Set("TextBoxesFG", ToHexString(TextBoxesForeground));
            Theme.Set("TextBoxesBC", ToHexString(TextBoxesBorder));

            Theme.Set("LabelsBC", ToHexString(LabelBackground));
            Theme.Set("LabelsFC", ToHexString(LabelForeground));
            Theme.Set("LabelsTransparent", LabelTransparent.ToString());

            Theme.Set("LightImages", LightImages.ToString());
            Theme.Set("AccentBG", ToHexString(Accent));
            Theme.Set("SelectionBG", ToHexString(Selection));

            ThemeIni.Save("RAMTheme.ini");
        }

        private void SetBG_Click(object sender, EventArgs e)
        {
            string Selected = Parts.SelectedItem as string;

            if (string.IsNullOrEmpty(Selected)) return;

            if (SelectColor.ShowDialog() == DialogResult.OK)
            {
                switch (Selected)
                {
                    case "Accounts":
                        AccountBackground = SelectColor.Color;
                        break;

                    case "Buttons":
                        ButtonsBackground = SelectColor.Color;
                        break;

                    case "Forms":
                        FormsBackground = SelectColor.Color;
                        LightImages = FormsBackground.GetBrightness() < 0.5;
                        break;

                    case "Text Boxes":
                        TextBoxesBackground = SelectColor.Color;
                        break;

                    case "Labels":
                        LabelBackground = SelectColor.Color;
                        break;

                    case "Highlights":
                        Accent = SelectColor.Color;
                        break;

                    case "Selection":
                        Selection = SelectColor.Color;
                        break;
                }

                AccountManager.Instance.ApplyTheme();
                SaveTheme();
            }
        }

        private void SetFG_Click(object sender, EventArgs e)
        {
            string Selected = Parts.SelectedItem as string;

            if (string.IsNullOrEmpty(Selected)) return;

            if (SelectColor.ShowDialog() == DialogResult.OK)
            {
                switch (Selected)
                {
                    case "Accounts":
                        AccountForeground = SelectColor.Color;
                        break;

                    case "Buttons":
                        ButtonsForeground = SelectColor.Color;
                        break;

                    case "Forms":
                        FormsForeground = SelectColor.Color;
                        break;

                    case "Text Boxes":
                        TextBoxesForeground = SelectColor.Color;
                        break;

                    case "Labels":
                        LabelForeground = SelectColor.Color;
                        break;
                }

                AccountManager.Instance.ApplyTheme();
                SaveTheme();
            }
        }

        private void ThemeEditor_FormClosing(object sender, FormClosingEventArgs e)
        {
            Hide();
            e.Cancel = true;
        }

        private void DarkPreset_Click(object sender, EventArgs e) => ApplyPreset(true);
        private void LightPreset_Click(object sender, EventArgs e) => ApplyPreset(false);

        private void ApplyPreset(bool Dark)
        {
            UsePreset(Dark);
            AccountManager.Instance.ApplyTheme();
            SaveTheme();
        }

        private void ShowControls(params Control[] controls)
        {
            SetFG.Visible = !(Parts.SelectedItem is "Highlights") && !(Parts.SelectedItem is "Selection"); // Text on these is picked automatically
            SetBorder.Visible = false;
            ChangeStyle.Visible = false;
            HideHeaders.Visible = false;
            ToggleDarkTopBar.Visible = false;
            ToggleTransparentBG.Visible = false;

            foreach (Control control in controls)
                control.Visible = true;
        }

        private void Selection_SelectedIndexChanged(object sender, EventArgs e)
        {
            string Selected = Parts.SelectedItem as string;

            if (string.IsNullOrEmpty(Selected)) return;

            if (Selected == "Buttons")
                ShowControls(SetBorder, ChangeStyle);
            else if (Selected == "Text Boxes")
                ShowControls(SetBorder);
            else if (Selected == "Accounts")
                ShowControls(HideHeaders);
            else if (Selected == "Forms")
                ShowControls(ToggleDarkTopBar);
            else if (Selected == "Labels")
                ShowControls(ToggleTransparentBG);
            else
                ShowControls();
        }

        private void SetBorder_Click(object sender, EventArgs e)
        {
            string Selected = Parts.SelectedItem as string;

            if (string.IsNullOrEmpty(Selected)) return;

            if (SelectColor.ShowDialog() == DialogResult.OK)
            {
                switch (Selected)
                {
                    case "Buttons":
                        ButtonsBorder = SelectColor.Color;
                        break;

                    case "Text Boxes":
                        TextBoxesBorder = SelectColor.Color;
                        break;
                }

                AccountManager.Instance.ApplyTheme();
                SaveTheme();
            }
        }

        private void ChangeStyle_Click(object sender, EventArgs e)
        {
            ButtonStyle = ButtonStyle.Next();
            AccountManager.Instance.ApplyTheme();
            SaveTheme();
        }

        private void HideHeaders_Click(object sender, EventArgs e)
        {
            ShowHeaders = !ShowHeaders;
            AccountManager.Instance.ApplyTheme();
            SaveTheme();
        }

        private void ToggleTransparentBG_Click(object sender, EventArgs e)
        {
            LabelTransparent = !LabelTransparent;
            AccountManager.Instance.ApplyTheme();
            SaveTheme();
        }

        private void ToggleDarkTopBar_Click(object sender, EventArgs e)
        {
            UseDarkTopBar = !UseDarkTopBar;
            AccountManager.Instance.ApplyTheme();
            SaveTheme();
        }
    }
}