// =====================================================================================
//  DecompilerFormTools.cs - V0.9.5 additions to the decompiler window (part of
//                           DecompilerForm)
// -------------------------------------------------------------------------------------
//  * "Explain the machine code" (ticked by default): each instruction in words in the
//    Machine code tab, with a summary above each routine (Explain.cs)
//  * "Assembler": the .asm for pasmo, sjasmplus or z88dk (AsmWriter.cs)
//  * File > Save Machine Code as a Web Page: the explained listing with links and
//    pictures of the data (HtmlListing.cs)
//  * Tools > Make a Control File by Running the Program: runs it in the ZX81 ROM (the
//    user's own file, remembered in the settings) and makes a control file from what
//    ran (Zx81Trace.cs)
// =====================================================================================
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ZX81Compiler
{
    public partial class DecompilerForm
    {
        CheckBox chkExplain;
        ComboBox cboSyntax;

        /// <summary>The options for the Machine code tab and Save .asm.</summary>
        AsmOptions AsmOpts
        {
            get
            {
                return new AsmOptions
                {
                    Explain = chkExplain != null && chkExplain.Checked,
                    Syntax = cboSyntax == null ? AsmSyntax.Pasmo : (AsmSyntax)cboSyntax.SelectedIndex,
                    OutputName = path != null ? Path.GetFileNameWithoutExtension(path) : null
                };
            }
        }

        void AddMachineCodeTools(FlowLayoutPanel opts, ToolStripMenuItem file, MenuStrip menu, ToolStrip tools)
        {
            chkExplain = new CheckBox { Text = "Explain the machine code", Checked = true, AutoSize = true, Margin = new Padding(18, 3, 3, 3) };
            chkExplain.CheckedChanged += (s, e) => { if (result != null) RedrawAsm(); };
            var lbl = new Label { Text = "Assembler:", AutoSize = true, Margin = new Padding(12, 6, 2, 3) };
            cboSyntax = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            cboSyntax.Items.AddRange(new object[] { "pasmo", "sjasmplus", "z88dk" });
            cboSyntax.SelectedIndex = 0;
            cboSyntax.SelectedIndexChanged += (s, e) => { if (result != null) RedrawAsm(); };
            var tip = new ToolTip();
            tip.SetToolTip(chkExplain, "Write what each instruction does in words beside it, and a summary above each routine");
            tip.SetToolTip(cboSyntax, "Which assembler the .asm is written for. Each one assembles it back to the same bytes");
            opts.Controls.Add(chkExplain); opts.Controls.Add(lbl); opts.Controls.Add(cboSyntax);

            int at = file.DropDownItems.IndexOfKey("exitSeparator");
            if (at < 0) at = file.DropDownItems.Count - 1;
            file.DropDownItems.Insert(at, new ToolStripMenuItem("Save machine code as a &web page (.html)...", null, (s, e) => SaveHtml()));
            tools.Items.Add(new ToolStripButton("Save web page...", null, (s, e) => SaveHtml()));

            var t = new ToolStripMenuItem("&Tools");
            t.DropDownItems.Add(new ToolStripMenuItem("&Make a control file by running the program...", null, (s, e) => MakeControlFile()));
            t.DropDownItems.Add(new ToolStripMenuItem("Set the ZX81 &ROM file...", null, (s, e) => ChooseRom()));
            menu.Items.Insert(Math.Max(0, menu.Items.Count - 1), t);
        }

        void SaveHtml()
        {
            if (!Ready()) return;
            if (result.Code.Blocks.Count == 0) { UiCommon.Error(this, "This program has no machine code to show."); return; }
            string html = HtmlListing.Build(result.File, result.Code, result.Name, ctl);
            string f = UiCommon.SaveText(this, html, "Save the machine code as a web page", "Web page (*.html)|*.html|All files (*.*)|*.*", Stem + ".html");
            if (f != null) status.Text = "Saved " + f + " - open it in a web browser.";
        }

        /// <summary>Ask for the ZX81 ROM and remember it. Returns the file, or null.</summary>
        string ChooseRom()
        {
            using (var d = new OpenFileDialog { Title = "The ZX81 ROM (an 8K file, e.g. zx81.rom)", Filter = "ROM files (*.rom;*.bin)|*.rom;*.bin|All files (*.*)|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return null;
                if (new FileInfo(d.FileName).Length < 0x2000) { UiCommon.Error(this, "That isn't a ZX81 ROM: it should be 8192 bytes."); return null; }
                var c = ToolConfig.Load();
                c.RomPath = d.FileName;
                try { c.Save(); } catch (Exception e) { UiCommon.Error(this, "Could not save the settings:\n" + e.Message); }
                status.Text = "ZX81 ROM: " + d.FileName;
                return d.FileName;
            }
        }

        void MakeControlFile()
        {
            if (!Ready()) return;
            string rom = ToolConfig.FindRom(null);
            if (rom == null)
            {
                MessageBox.Show(this, "To run the program, the decompiler needs the ZX81 ROM: an 8K file such as zx81.rom (the same one an emulator uses). " +
                    "It isn't part of the Toolkit because it is copyright.\n\nChoose the ROM file next; it will be remembered.", "ZX81 ROM", MessageBoxButtons.OK, MessageBoxIcon.Information);
                rom = ChooseRom();
                if (rom == null) return;
            }
            var o = new TraceOptions();
            using (var dlg = new Form { Text = "Make a control file by running the program", FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                                        StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(470, 190), Font = Font })
            {
                var info = new Label { Text = "The program runs in the ZX81 ROM (without the picture). Every byte it runs as an instruction becomes CODE, " +
                                              "and bytes its machine code uses but never runs become DATA. Your labels and comments are kept.",
                                       Location = new Point(12, 10), Size = new Size(446, 48) };
                var l1 = new Label { Text = "Run it for (seconds):", Location = new Point(12, 68), AutoSize = true };
                var secs = new NumericUpDown { Location = new Point(160, 65), Width = 70, Minimum = 1, Maximum = 600, Value = 60 };
                var keys = new CheckBox { Text = "Press keys at random (to get past menus and play a little)", Checked = true, Location = new Point(12, 98), AutoSize = true };
                var romLbl = new Label { Text = "ROM: " + rom, Location = new Point(12, 126), Size = new Size(446, 18), ForeColor = SystemColors.GrayText };
                var ok = new Button { Text = "Run", DialogResult = DialogResult.OK, Location = new Point(290, 152), Width = 80 };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(378, 152), Width = 80 };
                dlg.Controls.AddRange(new Control[] { info, l1, secs, keys, romLbl, ok, cancel });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                o.Frames = (int)secs.Value * 50;
                o.RandomKeys = keys.Checked;
            }
            try
            {
                Cursor = Cursors.WaitCursor;
                var tr = Trace.Run(result.File, File.ReadAllBytes(rom), o);
                var made = tr.ToControlFile(result.File, ctl);
                ctl = made;
                if (ctlPath == null) ctlPath = ControlFile.SidecarPath(path);
                ctlDirty = true;
                Redecompile();
                status.Text = "Control file made: " + made.Code.Count + " CODE and " + made.Data.Count + " DATA range(s) from " + tr.Runs + " run(s) - File > Save Control File to keep it." + CtlNote;
                if (tr.Notes.Count > 0) MessageBox.Show(this, string.Join("\n\n", tr.Notes), "Make a control file", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception e) { UiCommon.Error(this, "Could not run the program:\n" + e.Message); }
            finally { Cursor = Cursors.Default; }
        }
    }
}
