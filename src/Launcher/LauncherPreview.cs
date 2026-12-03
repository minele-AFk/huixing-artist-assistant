using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Huixing.ArtistLauncher
{
    // Creates controls on an invisible Form; no Show/Run, input, install or game process.
    internal static class LauncherPreview
    {
        internal static void Render(string destination)
        {
            destination=Path.GetFullPath(destination);Directory.CreateDirectory(destination);int checks=0;
            var sizes=new[]{new Size(1100,780),new Size(1004,741),new Size(1440,1000)};
            foreach(var size in sizes)for(int page=0;page<3;page++)
            using(var form=new Launcher(true))
            {
                form.ShowPage(page);CreateHandles(form);form.PerformAutoScale();
                float dpi=form.DeviceDpi/96f;form.ClientSize=new Size((int)(size.Width*dpi),(int)(size.Height*dpi));Layout(form);
                var leaves=All(form.PreviewPage(page)).Where(c=>c is Button||c is TextBox).Concat(form.PreviewNavigation).ToArray();
                if(leaves.Any(c=>c.Width<24||c.Height<16))throw new InvalidDataException("A launcher control has collapsed");
                foreach(var leaf in leaves)
                {
                    if(leaf.Left<0||leaf.Top<0||leaf.Right>leaf.Parent.ClientSize.Width+1||leaf.Bottom>leaf.Parent.ClientSize.Height+1)
                        throw new InvalidDataException("Control exceeds its parent: "+leaf.Text);
                    if(leaf is Button)
                    {
                        var measured=TextRenderer.MeasureText(leaf.Text,leaf.Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
                        if(measured.Width>leaf.Width-leaf.Padding.Left-24*dpi)throw new InvalidDataException("Button label is clipped: "+leaf.Text+"; width="+leaf.Width+"; measured="+measured.Width+"; font="+leaf.Font.Size+"; dpi="+leaf.DeviceDpi+"; autoscale="+form.AutoScaleDimensions+"; current="+form.CurrentAutoScaleDimensions);
                    }
                }
                checks+=leaves.Length;
                using(var bitmap=new Bitmap(form.Width,form.Height))
                {form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));bitmap.Save(Path.Combine(destination,"launcher-"+size.Width+"-page"+page+".png"),ImageFormat.Png);}
            }
            File.WriteAllText(Path.Combine(destination,"report.json"),"{\"ok\":true,\"rendered_pages\":9,\"control_checks\":"+checks+",\"visible_window_opened\":false,\"game_started\":false,\"installed\":false}");
        }
        static void Layout(Control control){control.PerformLayout();foreach(Control child in control.Controls)Layout(child);}
        static void CreateHandles(Control control){var unused=control.Handle;foreach(Control child in control.Controls)CreateHandles(child);}
        static IEnumerable<Control> All(Control parent){foreach(Control child in parent.Controls){yield return child;foreach(var descendant in All(child))yield return descendant;}}
    }
}
