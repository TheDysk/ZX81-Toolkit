// =====================================================================================
//  HtmlListing.cs - the disassembly as one self-contained web page (V0.9.5)
// -------------------------------------------------------------------------------------
//  zx81dc --html file, or the decompiler's "Save as web page". The page has:
//    * a contents list: each block of machine code, and each routine with its summary
//      (Explain.cs), linked to where it starts
//    * the listing, as in the .asm (labels and comments from the .ctl file included),
//      with each instruction explained in words, and every jump and call a link to its
//      target; ROM routines and system variables show what they are on hover
//    * pictures of the data: each run of data drawn as ZX81 characters and as 8x8 tiles
//      (one byte per row of 8 dots), the two ways ZX81 programs keep their graphics
//  The page needs nothing else: no scripts, fonts or images from elsewhere.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ZX81Compiler
{
    public static class HtmlListing
    {
        public static string Build(PFile p, CodeAnalysis ca, string sourceName, ControlFile ctl)
        {
            var opts = new AsmOptions { Explain = true };
            var L = AsmWriter.Build(p, ca, sourceName, ctl, opts);
            var sb = new StringBuilder();
            string title = "Machine code of " + sourceName;
            sb.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\">\n<title>").Append(H(title)).Append("</title>\n");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<style>\n").Append(Css).Append("</style></head><body>\n");
            sb.Append("<header><h1>").Append(H(title)).Append("</h1>\n<p class=\"sub\">Disassembled and explained by the ZX81 BASIC Toolkit decompiler ")
              .Append(H(Versions.Show(Versions.Decompiler))).Append(".</p></header>\n<main>\n");

            // ---- about the program
            sb.Append("<section><h2>About this program</h2><ul class=\"plain\">\n");
            foreach (var h in L.Header.Skip(3)) if (h.Length > 0) sb.Append("<li>").Append(LinkAddresses(H(h), L)).Append("</li>\n");
            sb.Append("</ul>\n<p class=\"help\">Each instruction has its address, its bytes and what it does in words. " +
                      "Click a label or a jump to go there; hover over a ROM routine or system variable to see what it is.</p></section>\n");

            // ---- contents: blocks and routines
            sb.Append("<section><h2>Contents</h2>\n<table class=\"toc\"><tr><th>Where</th><th>What</th></tr>\n");
            foreach (var it in L.Items)
            {
                if (it.Kind == AsmKind.Block)
                    sb.Append("<tr class=\"blk\"><td><a href=\"#b").Append(it.Addr.ToString("X4")).Append("\">").Append(it.Addr.ToString("X4")).Append("h</a></td><td>")
                      .Append(H(it.Text)).Append(" (").Append(it.End - it.Addr).Append(" bytes)</td></tr>\n");
                else if (it.Kind == AsmKind.Summary)
                {
                    sb.Append("<tr><td><a href=\"#").Append(Anchor(it.Addr)).Append("\">").Append(H(it.Routine.Name)).Append("</a></td><td>");
                    sb.Append(H(it.Lines[0].Substring(it.Lines[0].IndexOf(':') + 2)));
                    var basic = it.Lines.FirstOrDefault(x => x.TrimStart().StartsWith("In BASIC terms"));
                    if (basic != null) sb.Append("<br><span class=\"basic\">").Append(H(basic.Trim())).Append("</span>");
                    sb.Append("</td></tr>\n");
                }
            }
            sb.Append("</table></section>\n");

            // ---- glossaries
            if (L.RomGlossary.Count > 0 || L.SysvarGlossary.Count > 0)
            {
                sb.Append("<section><h2>ROM routines and system variables it uses</h2>\n");
                if (L.RomGlossary.Count > 0) { sb.Append("<h3>ROM routines</h3><ul class=\"plain\">"); foreach (var g in L.RomGlossary) sb.Append("<li>").Append(Bold(H(g))).Append("</li>"); sb.Append("</ul>\n"); }
                if (L.SysvarGlossary.Count > 0) { sb.Append("<h3>System variables</h3><ul class=\"plain\">"); foreach (var g in L.SysvarGlossary) sb.Append("<li>").Append(Bold(H(g))).Append("</li>"); sb.Append("</ul>\n"); }
                sb.Append("</section>\n");
            }

            // ---- the listing
            sb.Append("<section><h2>Listing</h2>\n");
            var data = new List<AsmItem>();
            Action flushData = () =>
            {
                if (data.Count == 0) return;
                int st = data[0].Addr, en = data[data.Count - 1].End;
                if (en - st >= 8 && !data.All(d => d.Note != null)) sb.Append(Pictures(p.Mem, st, en));
                data.Clear();
            };
            bool open = false;
            foreach (var it in L.Items)
            {
                if (it.Kind != AsmKind.Data) flushData();
                switch (it.Kind)
                {
                    case AsmKind.Block:
                        if (open) sb.Append("</table>\n");
                        sb.Append("<h3 id=\"b").Append(it.Addr.ToString("X4")).Append("\">").Append(H(it.Text)).Append(": ")
                          .Append(it.Addr.ToString("X4")).Append("h-").Append((it.End - 1).ToString("X4")).Append("h</h3>\n<table class=\"lst\">\n");
                        open = true;
                        break;
                    case AsmKind.Summary:
                        sb.Append("<tr class=\"sum\"><td colspan=\"4\"><div class=\"summary\"><b>").Append(H(it.Lines[0])).Append("</b>");
                        foreach (var s in it.Lines.Skip(1)) sb.Append("<br>").Append(LinkNames(H(s.Trim()), L));
                        sb.Append("</div></td></tr>\n");
                        break;
                    case AsmKind.Label:
                        sb.Append("<tr class=\"lbl\"><td colspan=\"4\" id=\"").Append(Anchor(it.Addr)).Append("\">").Append(H(it.Text)).Append(":</td></tr>\n");
                        break;
                    case AsmKind.Comment:
                        sb.Append("<tr class=\"cmt\"><td></td><td colspan=\"3\">; ").Append(H(it.Text)).Append("</td></tr>\n");
                        break;
                    case AsmKind.Instr:
                        sb.Append("<tr><td class=\"ad\">").Append(it.Addr.ToString("X4")).Append("</td><td class=\"by\">").Append(it.Bytes)
                          .Append("</td><td class=\"in\">").Append(LinkInstr(H(it.Text), it, L)).Append("</td><td class=\"ex\">")
                          .Append(H(it.Explain ?? "")).Append("</td></tr>\n");
                        break;
                    case AsmKind.Data:
                        sb.Append("<tr class=\"db\"><td class=\"ad\">").Append(it.Addr.ToString("X4")).Append("</td><td class=\"by\">")
                          .Append(string.Join(" ", Enumerable.Range(it.Addr, it.End - it.Addr).Select(a => p.Mem[a].ToString("X2"))))
                          .Append("</td><td class=\"in\">DB ").Append(H(it.Text)).Append("</td><td class=\"ex\">")
                          .Append(it.Note != null ? H(it.Note) : "data: " + ZxText(p.Mem, it.Addr, it.End)).Append("</td></tr>\n");
                        data.Add(it);
                        break;
                }
            }
            flushData();
            if (open) sb.Append("</table>\n");
            if (!L.Items.Any(i => i.Kind == AsmKind.Block)) sb.Append("<p>No machine code was found in this program.</p>\n");
            sb.Append("</section>\n</main>\n<footer>Made by the ZX81 BASIC Toolkit. Addresses are in hex. ")
              .Append("A control file (.ctl) next to the program adds your own labels and comments.</footer>\n</body></html>\n");
            return sb.ToString();
        }

        static string H(string s) { return WebUtility.HtmlEncode(s ?? ""); }

        static string Anchor(int a) { return "a" + a.ToString("X4"); }

        /// <summary>"CLS: clear the screen ..." with the name in bold.</summary>
        static string Bold(string s)
        {
            int i = s.IndexOf(':');
            int j = s.IndexOf(" (");
            int k = i > 0 && (j < 0 || i < j) ? i : j;
            return k > 0 ? "<b>" + s.Substring(0, k) + "</b>" + s.Substring(k) : s;
        }

        /// <summary>The instruction with its target as a link, and ROM / system variable names
        /// with what they are as a hover title.</summary>
        static string LinkInstr(string text, AsmItem it, AsmListing L)
        {
            return Regex.Replace(text, @"\b[A-Za-z_][A-Za-z0-9_]*\b", m =>
            {
                string w = m.Value;
                var hit = L.LabelAt.FirstOrDefault(kv => kv.Value == w);
                if (hit.Value != null) return "<a href=\"#" + Anchor(hit.Key) + "\">" + w + "</a>";
                foreach (var kv in Explain.RomInfo) if (kv.Value.Name == w) return "<span class=\"rom\" title=\"" + H(kv.Value.What + (kv.Value.Basic != null ? " (BASIC: " + kv.Value.Basic + ")" : "")) + "\">" + w + "</span>";
                foreach (var v in PFile.Sysvars) if (v.Name == w) return "<span class=\"sv\" title=\"" + H(v.Meaning) + "\">" + w + "</span>";
                return w;
            });
        }

        /// <summary>Routine names in a summary line as links.</summary>
        static string LinkNames(string s, AsmListing L)
        {
            return Regex.Replace(s, @"\b[A-Za-z_][A-Za-z0-9_]*\b", m =>
            {
                var hit = L.LabelAt.FirstOrDefault(kv => kv.Value == m.Value);
                return hit.Value != null ? "<a href=\"#" + Anchor(hit.Key) + "\">" + m.Value + "</a>" : m.Value;
            });
        }

        /// <summary>Addresses like 40EAh in the header as links to the listing.</summary>
        static string LinkAddresses(string s, AsmListing L)
        {
            return Regex.Replace(s, @"\b([0-9A-F]{4})h\b", m =>
            {
                int a = Convert.ToInt32(m.Groups[1].Value, 16);
                return L.LabelAt.ContainsKey(a) ? "<a href=\"#" + Anchor(a) + "\">" + m.Value + "</a>" : m.Value;
            });
        }

        /// <summary>Bytes as ZX81 characters (inverse shown white on black, ? for non-characters).</summary>
        static string ZxText(byte[] mem, int st, int en)
        {
            var sb = new StringBuilder("<span class=\"zx\">");
            for (int a = st; a < en; a++) sb.Append(ZxChar(mem[a]));
            return sb.Append("</span>").ToString();
        }

        static readonly string Blocks = " \u2598\u259D\u2580\u2596\u258C\u259E\u259B";   // codes 0-7: block graphics

        static string ZxChar(int c)
        {
            bool inv = (c & 0x80) != 0;
            int b = c & 0x7F;
            string ch;
            if (b >= 0x40) return "<i>?</i>";
            if (b <= 7) ch = Blocks[b].ToString();
            else if (b <= 0x0A) ch = "\u2592";
            else ch = H(Charset.Printable[b].ToString());
            return inv ? "<b>" + ch + "</b>" : ch;
        }

        /// <summary>A run of data drawn two ways: as ZX81 characters, 32 to a row (as on the
        /// screen), and as 8x8 tiles, one byte per row of dots (as a character set or UDGs).</summary>
        static string Pictures(byte[] mem, int st, int en)
        {
            var sb = new StringBuilder();
            sb.Append("<tr class=\"pic\"><td colspan=\"4\"><details><summary>Pictures of the data at ")
              .Append(st.ToString("X4")).Append("h-").Append((en - 1).ToString("X4")).Append("h (").Append(en - st).Append(" bytes)</summary>\n");
            sb.Append("<div class=\"pics\"><div><p>As ZX81 characters (32 to a row, as on the screen):</p><pre class=\"zxs\">");
            for (int a = st; a < en; a++) { sb.Append(ZxChar(mem[a])); if ((a - st) % 32 == 31) sb.Append('\n'); }
            sb.Append("</pre></div>\n<div><p>As 8&times;8 tiles (one byte per row of dots):</p>");
            int tiles = (en - st + 7) / 8, per = Math.Min(16, tiles), rows = (tiles + per - 1) / per;
            const int z = 3, gap = 2, tw = 8 * z + gap;
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(per * tw + gap).Append("\" height=\"").Append(rows * tw + gap)
              .Append("\" viewBox=\"0 0 ").Append(per * tw + gap).Append(' ').Append(rows * tw + gap).Append("\"><rect width=\"100%\" height=\"100%\" fill=\"#c8d2e6\"/>");
            for (int t = 0; t < tiles; t++)
            {
                int ox = gap + (t % per) * tw, oy = gap + (t / per) * tw;
                sb.Append("<rect x=\"").Append(ox).Append("\" y=\"").Append(oy).Append("\" width=\"").Append(8 * z).Append("\" height=\"").Append(8 * z).Append("\" fill=\"#fff\"/>");
                for (int r = 0; r < 8; r++)
                {
                    int a = st + t * 8 + r;
                    if (a >= en) break;
                    for (int bit = 0; bit < 8; bit++)
                        if ((mem[a] & (0x80 >> bit)) != 0)
                            sb.Append("<rect x=\"").Append(ox + bit * z).Append("\" y=\"").Append(oy + r * z).Append("\" width=\"").Append(z).Append("\" height=\"").Append(z).Append("\"/>");
                }
            }
            sb.Append("</svg></div></div></details></td></tr>\n");
            return sb.ToString();
        }

        const string Css = @"
body { font-family: system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif; margin: 0; color: #1b1f24; background: #fafafa; }
header { background: #1b1f24; color: #fff; padding: 18px 28px; }
header h1 { margin: 0; font-size: 22px; }
.sub { margin: 4px 0 0; color: #c9d1d9; font-size: 14px; }
main { padding: 8px 28px 28px; max-width: 1400px; }
h2 { font-size: 18px; margin: 26px 0 8px; border-bottom: 1px solid #d0d7de; padding-bottom: 4px; }
h3 { font-size: 15px; margin: 18px 0 6px; }
ul.plain { margin: 0; padding-left: 18px; font-size: 14px; line-height: 1.5; }
.help { font-size: 13px; color: #57606a; }
table { border-collapse: collapse; }
.toc td, .toc th { padding: 4px 10px; font-size: 14px; text-align: left; vertical-align: top; border-bottom: 1px solid #eaeef2; }
.toc tr.blk td { background: #eef2f7; font-weight: 600; }
.basic { color: #0a6b2b; font-size: 13px; }
table.lst { font-family: ui-monospace, Consolas, 'Courier New', monospace; font-size: 13px; width: 100%; }
table.lst td { padding: 1px 8px; vertical-align: top; white-space: nowrap; }
td.ad { color: #8c959f; } td.by { color: #8c959f; } td.in { color: #0b3d91; }
td.ex { color: #3d444d; font-family: system-ui, -apple-system, 'Segoe UI', sans-serif; white-space: normal; }
tr.lbl td { color: #7a1f8c; font-weight: 700; padding-top: 8px; }
tr.cmt td { color: #0a6b2b; }
tr.db td.in { color: #8a5a00; }
.summary { background: #fff8e6; border-left: 4px solid #e0a800; padding: 8px 12px; margin: 14px 0 4px;
           font-family: system-ui, -apple-system, 'Segoe UI', sans-serif; font-size: 13px; line-height: 1.5; white-space: normal; }
a { color: #0550ae; text-decoration: none; } a:hover { text-decoration: underline; }
.rom { color: #9a3412; border-bottom: 1px dotted; cursor: help; } .sv { color: #6d28d9; border-bottom: 1px dotted; cursor: help; }
.zx b, .zxs b { background: #000; color: #fff; font-weight: normal; } .zx i, .zxs i { color: #c00; font-style: normal; }
.zxs { background: #fff; border: 1px solid #d0d7de; padding: 6px; display: inline-block; line-height: 1.15; font-size: 14px; }
.pics { display: flex; gap: 28px; flex-wrap: wrap; font-family: system-ui, sans-serif; font-size: 13px; }
tr.pic details { margin: 6px 0 10px; } tr.pic summary { cursor: pointer; color: #57606a; font-family: system-ui, sans-serif; }
footer { color: #57606a; font-size: 12px; padding: 16px 28px; border-top: 1px solid #d0d7de; }
:target { background: #fff3b0; }
";
    }
}
