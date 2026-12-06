using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
namespace Huixing.ArtistLauncher
{
    static class Program
    {
        internal const string Version="0.2.5";
        [STAThread] static void Main(string[] args)
        {
            if(args.Length==2&&args[0]=="--self-check")
            {File.WriteAllText(args[1],"{\"ok\":true,\"version\":\""+Version+"\",\"gui_opened\":false,\"game_started\":false,\"installed\":false}");return;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2&&args[0]=="--render-preview")
            {try{LauncherPreview.Render(args[1]);}catch(Exception error){Directory.CreateDirectory(args[1]);File.WriteAllText(Path.Combine(args[1],"failure.txt"),error.ToString());Environment.ExitCode=1;}return;}
            Application.Run(new Launcher());
        }
    }
    sealed class Launcher:Form
    {
        internal readonly TextBox path=new TextBox{Dock=DockStyle.Fill,BorderStyle=BorderStyle.None};
        internal readonly TextBox log=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None};
        readonly Label state=new Label();readonly Panel workspace=new Panel();readonly Panel[] pages=new Panel[3];readonly StarButton[] nav=new StarButton[3];
        readonly ToolTip hints=new ToolTip();readonly Image artwork;
        internal Launcher(bool preview=false)
        {
            SuspendLayout();
            Text="绘星画师助手 · 星光画室";AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(1100,780);MinimumSize=new Size(1020,780);StartPosition=FormStartPosition.CenterScreen;
            Font=new Font("Microsoft YaHei UI",9.5f);ForeColor=Studio.Ink;BackColor=Studio.Paper;DoubleBuffered=true;
            using(var stream=typeof(Launcher).Assembly.GetManifestResourceStream("Huixing.StarlitStudio.png"))
            {if(stream!=null)using(var image=Image.FromStream(stream))artwork=new Bitmap(image);}
            var shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(shell);
            var rail=new Panel{Dock=DockStyle.Fill,BackColor=Studio.Rail,Margin=Padding.Empty};shell.Controls.Add(rail,0,0);
            rail.Controls.Add(At(Label("绘星",26,true),26,34,140,48));rail.Controls.Add(At(Label("画  师  助  手",9,false,true),29,85,140,26));
            rail.Controls.Add(At(Label("我的画室",9,false,true),28,148,140,24));
            string[] names={"开始创作","功能说明","偏好与帮助"};
            for(int i=0;i<3;i++){int n=i;nav[i]=MakeButton(names[i],()=>ShowPage(n));nav[i].TextAlign=ContentAlignment.MiddleLeft;nav[i].Padding=new Padding(18,0,0,0);rail.Controls.Add(At(nav[i],14,188+i*60,162,46));}
            var railFoot=new Panel{Dock=DockStyle.Bottom,Height=130};rail.Controls.Add(railFoot);railFoot.Controls.Add(At(Label("✧ 星光与灵感同在",10),23,8,165,32));railFoot.Controls.Add(At(Label("独立开发预览  "+Program.Version+"\nRight Shift / F6 打开助手",8,false,true),25,49,160,52));
            workspace.Dock=DockStyle.Fill;workspace.Padding=new Padding(28,24,28,20);shell.Controls.Add(workspace,1,0);
            for(int i=0;i<pages.Length;i++){pages[i]=new Panel{Dock=DockStyle.Fill,Visible=false,AutoScroll=true};workspace.Controls.Add(pages[i]);}
            BuildHome();BuildFeatures();BuildPreferences();ShowPage(0);
            path.Text=preview?@"C:\Games\Draw & Guess\beta":Installer.FindGame();
            path.TextChanged+=(s,e)=>{state.Text="待检查";state.ForeColor=Studio.Muted;};
            log.Text="已自动查找 Steam 游戏目录。\r\n确认目录后点“安装并开始”，首次会列出安装文件并请你确认。";
            hints.SetToolTip(path,"选择包含 Draw&Guess.exe 的目录；安装前请保存作品并退出游戏。");
            ResumeLayout(true);
        }
        internal void ShowPage(int index)
        {
            for(int i=0;i<pages.Length;i++){pages[i].Visible=i==index;nav[i].Primary=i==index;nav[i].Invalidate();}
            pages[index].BringToFront();
        }
        internal Control PreviewPage(int index)=>pages[index];
        internal StarButton[] PreviewNavigation=>nav;
        Label Label(string text,int size=10,bool bold=false,bool muted=false)
        {return new Label{Text=text,UseMnemonic=false,Dock=DockStyle.Fill,Margin=Padding.Empty,AutoSize=false,ForeColor=muted?Studio.Muted:Studio.Ink,Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent};}
        static T At<T>(T control,int x,int y,int width,int height) where T:Control
        {control.Dock=DockStyle.None;control.SetBounds(x,y,width,height);return control;}
        TableLayoutPanel Stack(Panel parent,params int[] heights)
        {
            var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=heights.Length,Margin=Padding.Empty};
            foreach(int height in heights)table.RowStyles.Add(new RowStyle(height==0?SizeType.Percent:SizeType.Absolute,height==0?100:height));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));parent.Controls.Add(table);return table;
        }
        StarButton MakeButton(string title,Action action,bool primary=false)
        {
            var button=new StarButton{Text=title,Primary=primary,Dock=DockStyle.Fill,Margin=new Padding(0),Font=new Font(Font.FontFamily,10,FontStyle.Regular)};
            button.Click+=(s,e)=>{try{action();}catch(Exception error){log.Text=error.GetBaseException().Message;state.Text="操作未完成";state.ForeColor=Studio.Muted;MessageBox.Show(this,log.Text,"操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Information);}};return button;
        }
        void Hero(Control parent,string title,string subtitle)
        {var hero=new StudioBanner(artwork){Dock=DockStyle.Fill,Title=title,Subtitle=subtitle,Margin=new Padding(0,0,0,18)};parent.Controls.Add(hero);}
        void BuildHome()
        {
            var table=Stack(pages[0],176,38,122,84,38,0,38);
            Hero(table,"让灵感，在这里落笔。","绘星画师助手  /  你的随身星光画室");
            table.Controls.Add(Label("01   连接你的画室",10,true));
            var card=new StudioCard{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12),Padding=new Padding(18,12,18,14)};table.Controls.Add(card);
            var inner=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));inner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));inner.RowStyles.Add(new RowStyle(SizeType.Absolute,29));inner.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.Controls.Add(inner);
            inner.Controls.Add(Label("Draw & Guess · 游戏目录",9,false,true),0,0);state.Text="待检查";state.ForeColor=Studio.Muted;state.Dock=DockStyle.Fill;state.TextAlign=ContentAlignment.MiddleRight;inner.Controls.Add(state,1,0);
            var entry=new Panel{Dock=DockStyle.Fill,BackColor=Studio.Paper,Padding=new Padding(12,12,8,5),Margin=new Padding(0,2,12,0)};path.BackColor=Studio.Paper;path.ForeColor=Studio.Ink;entry.Controls.Add(path);inner.Controls.Add(entry,0,1);
            var browse=MakeButton("选择目录",Browse);browse.Margin=new Padding(0,2,0,0);inner.Controls.Add(browse,1,1);
            var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,Margin=new Padding(0,2,0,16)};
            for(int i=0;i<3;i++)actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==0?24:38));
            var check=MakeButton("检查环境",Check);check.Margin=new Padding(0,0,12,0);actions.Controls.Add(check);
            var install=MakeButton("仅安装 / 更新",Install);install.Margin=new Padding(0,0,12,0);actions.Controls.Add(install);actions.Controls.Add(MakeButton("安装并开始",InstallAndLaunch,true));table.Controls.Add(actions);
            table.Controls.Add(Label("02   画室动态",10,true));
            var result=new StudioCard{Dock=DockStyle.Fill,Padding=new Padding(16),Margin=new Padding(0,0,0,12)};log.BackColor=Color.White;log.ForeColor=Studio.Muted;result.Controls.Add(log);table.Controls.Add(result);
            table.Controls.Add(Label("安装前请保存作品并退出游戏 · 支持 beta build26790399",9,false,true));
        }
        void Browse(){using(var dialog=new FolderBrowserDialog{Description="选择包含 Draw&Guess.exe 的游戏目录"})if(dialog.ShowDialog(this)==DialogResult.OK)path.Text=dialog.SelectedPath;}
        void BuildFeatures()
        {
            var table=Stack(pages[1],176,120,64,64,0);
            Hero(table,"选好工具，专心画画。","功能说明  /  按需展开你的绘画工具");
            table.Controls.Add(Label("图层、画笔、压感、填色与取色，可在游戏助手里按项目展开配置。\n右键或 G 对着画布取色；按住经过多个颜色，松开混色。\n右 Shift / F6 开关助手。",10));
            foreach(var pair in new[]{Tuple.Create("查看各功能操作方法",(Action)(()=>Open("功能说明.html"))),Tuple.Create("查看本版修复与验证",(Action)(()=>Open("版本说明.txt")))})
            {var button=MakeButton(pair.Item1,pair.Item2);button.Margin=new Padding(0,0,0,12);table.Controls.Add(button);}
            table.Controls.Add(Label("本版使用本地发行文件安装更新。皮肤扩展和在线更新已取消。",9,false,true));
        }
        void BuildPreferences()
        {
            var table=Stack(pages[2],176,46,64,64,64,64,64,0);
            Hero(table,"把画室，调成喜欢的模样。","偏好与帮助  /  工具为你的创作服务");
            table.Controls.Add(Label("游戏内的外观、快捷键与绘画功能，可从助手侧栏设置。",10));
            foreach(var pair in new[]{Tuple.Create("功能与使用说明",(Action)(()=>Open("功能说明.html"))),Tuple.Create("查看适配与测试范围",(Action)(()=>Open("版本说明.txt"))),Tuple.Create("打开助手配置目录",(Action)(()=>{Directory.CreateDirectory(Installer.Data);Process.Start(Installer.Data);})),Tuple.Create("备份并重置助手配置…",(Action)ResetSettings),Tuple.Create("备份并修复加载器…",(Action)RepairLoader)})
            {var button=MakeButton(pair.Item1,pair.Item2);button.Margin=new Padding(0,0,0,12);table.Controls.Add(button);}
            table.Controls.Add(Label("连续手绘、数位板与多人效果由你实测。助手保持独立浮层，游戏的原生界面与自动绘画插件保留。",9,false,true));
        }
        protected override void Dispose(bool disposing){if(disposing){hints.Dispose();artwork?.Dispose();}base.Dispose(disposing);}
        void Check(){string game=Installer.ValidateGame(path.Text);path.Text=game;bool installed=File.Exists(Path.Combine(game,"BepInEx","plugins","HuixingArtist","Huixing.ArtistAssistant.dll"));state.Text=installed?"已安装":"可以安装";state.ForeColor=Studio.Accent;log.Text="游戏版本匹配。\r\n助手插件："+(installed?"已安装":"尚未安装")+"\r\n数据目录："+Installer.Data;}
        void Install()=>InstallCore(false);
        void InstallAndLaunch()
        {
            string game=Installer.ValidateGame(path.Text);Installer.EnsureStopped();
            if(Installer.InstalledMatches(game,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"payload"))){path.Text=game;Launch();return;}
            InstallCore(true);
        }
        void InstallCore(bool startAfterInstall)
        {
            string game=Installer.ValidateGame(path.Text);Installer.EnsureStopped();string payload=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"payload");
            var plan=Installer.Plan(game,payload);string lines=string.Join("\n",plan);
            if(MessageBox.Show(this,"将写入所选游戏目录：\n"+game+"\n\n"+lines+"\n\n已有助手 DLL 会备份，其他插件保留。确认安装？","安装绘星画师助手",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            path.Text=game;log.Text=Installer.Install(game,payload);state.Text="安装完成";state.ForeColor=Studio.Accent;
            if(startAfterInstall)Launch();
        }
        void Launch(){string game=Installer.ValidateGame(path.Text);Process.Start(new ProcessStartInfo("steam://run/"+Installer.SteamId(game)){UseShellExecute=true});log.Text="已请求 Steam 启动游戏。进入后按右 Shift / F6 打开助手。";}
        void RepairLoader()
        {
            string game=Installer.ValidateGame(path.Text);Installer.EnsureStopped();string payload=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"payload");var changes=Installer.PlanRepair(game,payload);
            if(changes.Count==0){ShowPage(0);log.Text="加载器文件完整，无需修复。";return;}
            if(MessageBox.Show(this,"将先备份，再修复以下加载器文件：\n"+string.Join("\n",changes)+"\n\n保留画作、配置和其他插件。继续？","修复加载器",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            log.Text=Installer.Repair(game,payload);ShowPage(0);
        }
        void Open(string file){string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file);if(!File.Exists(path))throw new FileNotFoundException("发行目录缺少说明文件");Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        void ResetSettings()
        {
            Installer.EnsureStopped();string file=Path.Combine(Installer.Data,"settings.json");if(!File.Exists(file)){ShowPage(0);log.Text="没有需要重置的配置";return;}
            if(MessageBox.Show(this,"先备份助手配置，然后送入回收站。不会改动游戏核心文件和画作快照。是否继续？","重置配置",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            string folder=Path.Combine(Installer.Data,"backups","settings-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));Directory.CreateDirectory(folder);File.Copy(file,Path.Combine(folder,"settings.json"));
            if(Installer.Hash(file)!=Installer.Hash(Path.Combine(folder,"settings.json")))throw new IOException("配置备份校验失败");
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);ShowPage(0);log.Text="已备份并重置助手配置。快照保留。";
        }
    }
}
