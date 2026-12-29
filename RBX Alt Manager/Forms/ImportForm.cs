using RBX_Alt_Manager.Classes;
using RBX_Alt_Manager.Forms;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace RBX_Alt_Manager
{
    public partial class ImportForm : Form
    {
        public ImportForm()
        {
            AccountManager.SetDarkBar(Handle);

            InitializeComponent();
            this.Rescale();

            Skin.SetPrimary(ImportButton);
        }

        public void ApplyTheme() => Skin.Apply(this);

        private void ImportForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }

        private void ImportButton_Click(object sender, EventArgs e)
        {
            string[] List = Accounts.Text.Split('\n');

            Accounts.Text = string.Empty;

            foreach (string Line in List)
            {
                string Token = Line.Trim();

                if (Token.Length == 0) continue;

                Account NewAccount = AccountManager.AddAccount(Token);

                if (NewAccount != null)
                    Accounts.Text += $"Added {NewAccount.Username}\n";
                else
                    Accounts.Text += $"Failed to add {Token}\n";
            }
        }
    }
}