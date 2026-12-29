using RBX_Alt_Manager.Classes;
using RBX_Alt_Manager.Forms;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace RBX_Alt_Manager
{
    public partial class ArgumentsForm : Form
    {
        public ArgumentsForm()
        {
            AccountManager.SetDarkBar(Handle);

            InitializeComponent();
            this.Rescale();

            Skin.SetPlaceholder(textBox1, "Roblox version");
        }

        public void ApplyTheme() => Skin.Apply(this);

        private void TeleportCB_CheckedChanged(object sender, EventArgs e)
        {
            AccountManager.IsTeleport = TeleportCB.Checked;
        }

        private void ArgumentsForm_Load(object sender, EventArgs e)
        {

        }

        public void HideForm() => this.InvokeIfRequired(() => Hide());

        public void ShowForm() => Show();

        private void ArgumentsForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            HideForm();
            e.Cancel = true;
        }

        private void OldJoin_CheckedChanged(object sender, EventArgs e)
        {
            AccountManager.UseOldJoin = OldJoin.Checked;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            AccountManager.CurrentVersion = textBox1.Text;
        }
    }
}