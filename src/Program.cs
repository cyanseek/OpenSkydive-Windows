using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

[assembly: AssemblyTitle("OpenSkydive")]
[assembly: AssemblyDescription("Voice and text desktop guidance for Windows")]
[assembly: AssemblyProduct("OpenSkydive")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace DeskPilot
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            try {
                var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
                var pref=Preferences.Load();
                if (args.Contains("--en")) pref.Language="en";
                if (args.Contains("--zh")) pref.Language="zh";
                Ui.Zh=pref.Language=="zh";
                var host=new Session(pref);
                app.MainWindow=host.Bar;
                host.Bar.Loaded+=(s,e)=>{ if (args.Contains("--demo")) host.ShowPractice(); };
                app.Run(host.Bar);
            } catch (Exception ex) {
                MessageBox.Show(ex.GetBaseException().Message,"OpenSkydive",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }

    internal sealed class Preferences
    {
        public int Shortcut { get;set; }
        public int Speed { get;set; }
        public string Language { get;set; }
        public string Instructions { get;set; }
        static string FileName { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSkydive","preferences.json"); } }
        public Preferences() { Language=Ui.Zh ? "zh" : "en"; Speed=1; Instructions=""; }
        internal static Preferences Load()
        {
            try {
                if (File.Exists(FileName)) {
                    var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(FileName,Encoding.UTF8));
                    if (p.Shortcut>=0 && p.Shortcut<4 && p.Speed>=0 && p.Speed<3 && (p.Language=="en" || p.Language=="zh")) return p;
                }
            } catch (Exception) { }
            return new Preferences();
        }
        internal void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllText(FileName,new JavaScriptSerializer().Serialize(this),Encoding.UTF8);
        }
    }

    internal sealed partial class Session
    {
        internal readonly Window Bar=Ui.Load("Bar.xaml");
        readonly Voice voice=new Voice();
        readonly Preferences prefs;
        readonly bool register;
        readonly Ink ink=new Ink();
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(22) };
        static readonly string[] shortcuts={ "Ctrl+Alt+Space","Ctrl+Shift+K","Ctrl+Alt+Z","Ctrl+Space" };
        internal Practice practice;
        internal Target target;
        bool model, hotkeyRegistered, previousEscape;
        DateTime lastEscape;
        Step lastMark;
        internal int Delay { get { return new[]{720,360,120}[prefs.Speed]; } }
        static string T(string en,string zh) { return Ui.T(en,zh); }
        internal TControl Get<TControl>(string name) where TControl:FrameworkElement { return (TControl)Bar.FindName(name); }
        Button Button(string id) { return Get<Button>(id); }
        TextBox Prompt { get { return Get<TextBox>("Prompt"); } }
        StackPanel Options { get { return Get<StackPanel>("Options"); } }
        string Shortcut { get { return shortcuts[prefs.Shortcut]; } }
        internal string Status { get { return Get<TextBlock>("Status").Text; } set { Get<TextBlock>("Status").Text=value; } }
        bool IsDemo { get { return practice!=null && target!=null && Ui.Handle(practice.Window)==target.Handle; } }
        internal Session(Preferences settings, bool registerHotKey=true)
        {
            prefs=settings;
            register=registerHotKey;
            var a=SystemParameters.WorkArea;
            Bar.Width=Math.Min(582,a.Width);
            Bar.Left=a.Left+(a.Width-Bar.Width)/2;
            Bar.Top=a.Top;
            Bar.SourceInitialized+=(s,e)=>{
                if (register) {
                    HwndSource.FromHwnd(Ui.Handle(Bar)).AddHook(WindowMessage);
                    BindHotKey();
                    timer.Tick+=PollStop;
                    timer.Start();
                }
            };
            Bar.Loaded+=(s,e)=>Prompt.Focus();
            Bar.Closing+=(s,e)=>{
                timer.Stop();
                Stop(false);
                if (hotkeyRegistered) Native.UnregisterHotKey(Ui.Handle(Bar),1);
                if (practice!=null) practice.Window.Close();
            };
            Bar.StateChanged+=(s,e)=>{ if (Bar.WindowState==WindowState.Minimized) Stop(true); };
            Get<DockPanel>("Grip").MouseLeftButtonDown+=(s,e)=>Bar.DragMove();
            Button("Quit").Click+=(s,e)=>Bar.Close();
            Button("Min").Click+=(s,e)=>Bar.WindowState=WindowState.Minimized;
            Button("Stop").Click+=(s,e)=>Stop(true);
            Button("Clear").Click+=(s,e)=>{ ink.Clear(); lastMark=null; Status=T("Annotations cleared.","已清除标注。"); };
            Button("Try").Click+=(s,e)=>ShowPractice();
            Button("Arm").Click+=(s,e)=>OpenArm();
            Button("Guide").Click+=(s,e)=>Examples();
            Button("Go").Click+=(s,e)=>Submit();
            Button("Speak").Click+=(s,e)=>ToggleVoice();
            Button("Settings").Click+=(s,e)=>ShowPreferences();
            Button("Mode").Click+=(s,e)=>SwitchMode();
            Button("Accept").Click+=(s,e)=>Approve(true);
            Button("Decline").Click+=(s,e)=>Approve(false);
            Button("ProviderSettings").Click+=(s,e)=>{
#if VISION
                Vision.Setup();
#endif
                ProviderDescription();
            };
            Button("Save").Click+=(s,e)=>SavePreferences();
            Prompt.TextChanged+=(s,e)=>Get<TextBlock>("Hint").Visibility=String.IsNullOrEmpty(Prompt.Text) ? Visibility.Visible : Visibility.Collapsed;
            Prompt.PreviewKeyDown+=(s,e)=>{
                if (e.Key==Key.Return) { e.Handled=true; Submit(); }
                else if (e.Key==Key.Up && String.IsNullOrEmpty(Prompt.Text)) { Prompt.Text=previousGoal; Prompt.CaretIndex=Prompt.Text.Length; e.Handled=true; }
                else if (active!=null && e.Key!=Key.Escape && e.Key!=Key.LeftCtrl && e.Key!=Key.RightCtrl) Stop(false);
            };
            Bar.PreviewKeyDown+=(s,e)=>{
                if (Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.D) { e.Handled=true; ToggleVoice(); }
                if (e.Key==Key.Escape) { e.Handled=true; Stop(true); }
            };
            voice.Heard=(s,confident)=>{
                if (s=="stop" || s=="Stop" || s=="停止") { Stop(true); return; }
                if (confident && !model && String.IsNullOrWhiteSpace(Prompt.Text)) Start(s);
                else { Stop(false); Prompt.Text=s; Status=T("Check the transcript, then press Enter.","核对识别结果后按回车。"); }
            };
            voice.Preview=s=>{ if (active==null) Status="●   "+s; };
            voice.Failed=s=>{ UpdateVoice(); Status=s; };
            Localize();
            Ready();
        }
        void Ready()
        {
            Status=T("Focus an app and press ","选中目标应用后按 ")+Shortcut+T("  ·  Double Esc stops","  ·  双按 Esc 停止");
        }
        void Localize()
        {
            Button("Try").Content=T("Practice","图表练习");
            Button("Arm").Content=T("RoboDive Sim","机械臂仿真");
            Button("Guide").Content=T("Examples","示例");
            Button("Clear").Content=T("Clear","清除标注");
            Button("Stop").Content=T("■  Stop","■  停止");
            Button("Accept").Content=T("Allow once","仅允许本次");
            Button("Decline").Content=T("Cancel","取消");
            Button("ProviderSettings").Content=T("Vision settings","视觉模型设置");
            Button("Save").Content=T("Save","保存");
            Ui.Label(Button("Go"),T("Send (Enter)","执行（回车）"));
            Ui.Label(Button("Mode"),T("Switch between local commands and vision","切换本地指令与视觉模型"));
            Ui.Label(Button("Min"),T("Minimize and stop","最小化并停止"));
            Ui.Label(Button("Quit"),T("Quit","退出"));
            Ui.Label(Button("Settings"),T("Settings","设置"));
            Ui.Label(Button("Stop"),T("Stop and mute (Esc twice)","停止并静音（双按 Esc）"));
            System.Windows.Automation.AutomationProperties.SetName(Prompt,T("Command","指令"));
            Get<TextBlock>("PrefTitle").Text=T("Shortcut                          Action speed                Language","唤起快捷键                         动作速度                      界面与语音");
            Get<TextBlock>("InstructionLabel").Text=T("Vision instructions · saved on this PC","视觉模型自定义指令 · 保存在本机");
            UpdateVoice();
            ShowTarget();
        }
        void ShowTarget()
        {
            var t=Get<TextBlock>("Target");
            t.Text=target==null ? T("No window selected","尚未选择窗口") : IsDemo ? T("Practice · Sample data","图表练习 · 示例数据") : target.App+"  ·  "+target.Title;
            t.ToolTip=t.Text;
            Button("Mode").Content=model ? T("Vision","视觉") : T("Local","本地");
            Get<TextBlock>("Hint").Text=model ? T("Describe what to do in the selected app","描述希望在目标应用中完成的任务") :
                IsDemo ? T("Make it a bar chart and move the legend right","改成柱状图，图例移到右边") :
                target!=null && target.Arm ? T("Arm, sort the blocks","机械臂，全部分拣") :
                target!=null ? T("Circle File   ·   Click File   ·   Type Hello","圈出文件  ·  点击文件  ·  输入你好") :
                T("Open Notepad, or try the practice chart","打开记事本，或试试下方的图表练习");
        }
        void ShowPreferences()
        {
            Stop(false);
            if (Options.IsVisible) { Options.Visibility=Visibility.Collapsed; Ready(); return; }
            Options.Visibility=Visibility.Visible;
            var shortcut=Get<ComboBox>("Shortcut"); shortcut.ItemsSource=shortcuts; shortcut.SelectedIndex=prefs.Shortcut;
            var speed=Get<ComboBox>("Speed"); speed.ItemsSource=Ui.Zh ? new[]{"从容","均衡","迅速"} : new[]{"Deliberate","Balanced","Fast"}; speed.SelectedIndex=prefs.Speed;
            var language=Get<ComboBox>("Language"); language.ItemsSource=new[]{"English","简体中文"}; language.SelectedIndex=Ui.Zh ? 1 : 0;
            Get<TextBox>("Instructions").Text=prefs.Instructions;
            ProviderDescription();
            Status=T("Local mode uses Windows controls. No screenshots leave this PC.","本地模式读取目标窗口控件，不会外发截图。");
        }
        void ProviderDescription()
        {
#if VISION
            Get<TextBlock>("Provider").Text=String.IsNullOrEmpty(Vision.Status) ? T("Optional vision provider · off","可选视觉服务 · 未配置") : Vision.Status;
#else
            Button("ProviderSettings").IsEnabled=false;
            Get<TextBlock>("Provider").Text=T("Offline build","离线版本");
#endif
        }
        void SavePreferences()
        {
            prefs.Shortcut=Get<ComboBox>("Shortcut").SelectedIndex;
            prefs.Speed=Get<ComboBox>("Speed").SelectedIndex;
            Ui.Zh=Get<ComboBox>("Language").SelectedIndex==1;
            prefs.Language=Ui.Zh ? "zh" : "en";
            prefs.Instructions=Get<TextBox>("Instructions").Text;
            Options.Visibility=Visibility.Collapsed;
            Localize();
            if (practice!=null) practice.Paint();
            Ready();
            if (register) BindHotKey();
            try { prefs.Save(); } catch { Status=T("Settings apply for this session only.","设置仅在本次运行中有效。"); }
        }
        void SwitchMode()
        {
            Stop(false);
#if VISION
            if (model) { model=false; ShowTarget(); Ready(); return; }
            if (String.IsNullOrWhiteSpace(Vision.Status)) Vision.Setup();
            if (String.IsNullOrWhiteSpace(Vision.Status)) { Status=T("Vision is not configured.","尚未配置视觉服务。"); return; }
            model=true;
            ShowTarget();
            Status=T("Review each task before sharing window images with ","每项任务需确认后才会将窗口图像发送至 ")+Vision.Status;
#else
            Status=T("This build uses local commands.","当前版本使用本地指令。");
#endif
        }
        void UpdateVoice()
        {
            Button("Speak").Background=Ui.Color(voice.Active ? "#126751" : "#353B48");
            Ui.Label(Button("Speak"),voice.Active ? T("Mute (Ctrl+D)","静音（Ctrl+D）") : T("Listen with Windows speech (Ctrl+D)","启用 Windows 语音（Ctrl+D）"));
        }
        void ToggleVoice()
        {
            try {
                if (voice.Active) { voice.Dispose(); Status=T("Microphone off.","已静音。"); }
                else {
                    voice.Start(Bar.Dispatcher);
                    Status=T("● Listening locally. Ctrl+D to mute.","● 正在本机聆听，按 Ctrl+D 静音。");
                }
            } catch (Exception ex) { Status=ex.Message+T(" You can also use Win+H."," 也可在输入框中使用 Win+H。"); }
            UpdateVoice();
            Prompt.Focus();
        }
        void BindHotKey()
        {
            var h=Ui.Handle(Bar);
            if (hotkeyRegistered) Native.UnregisterHotKey(h,1);
            uint[] mods={3,6,3,2}, keys={32,75,90,32};
            hotkeyRegistered=Native.RegisterHotKey(h,1,mods[prefs.Shortcut]|0x4000,keys[prefs.Shortcut]);
            if (!hotkeyRegistered) Status=T("Shortcut in use. Pick another in Settings.","快捷键已被占用，请在设置中更换。");
        }
        void PollStop(object sender, EventArgs e)
        {
            bool esc=Native.Down(27);
            if (esc && !previousEscape) {
                var now=DateTime.UtcNow;
                if ((now-lastEscape).TotalMilliseconds<=1000) Stop(true);
                lastEscape=now;
            }
            previousEscape=esc;
        }
        IntPtr WindowMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if (msg!=0x312 || wParam.ToInt32()!=1) return IntPtr.Zero;
            handled=true;
            var current=Native.GetForegroundWindow();
            Stop(false);
            if (current==hwnd) { Bar.WindowState=WindowState.Minimized; return IntPtr.Zero; }
            Bar.WindowState=WindowState.Normal;
            Options.Visibility=Visibility.Collapsed;
            Select(current);
            Bar.Activate();
            Prompt.Focus();
            return IntPtr.Zero;
        }
        internal void Select(IntPtr hwnd)
        {
            target=null;
            lastMark=null;
            try {
                target=new Target(hwnd);
                Status=T("Selected ","已选择 ")+target.App+T("  ·  Type a request or press Ctrl+D to speak.","  ·  输入指令或按 Ctrl+D 说话。");
            } catch (Exception ex) { Status=ex.Message; }
            ShowTarget();
        }
        internal void ShowPractice()
        {
            Stop(false);
            model=false;
            Options.Visibility=Visibility.Collapsed;
            if (practice==null) {
                practice=new Practice();
                var screen=SystemParameters.WorkArea;
                practice.Window.Left=screen.Left+(screen.Width-practice.Window.Width)/2;
                practice.Window.Top=screen.Top+Math.Max(0, Math.Min(Bar.Top+Bar.ActualHeight+6,screen.Bottom-practice.Window.Height));
                practice.Window.Closing+=(s,e)=>{
                    if (IsDemo) { Stop(false); target=null; ShowTarget(); Ready(); }
                    practice=null;
                };
                practice.Window.Show();
            }
            practice.Window.Activate();
            Select(Ui.Handle(practice.Window));
            Status=T("Try “Circle dark mode”, then “Click it”.","试试“圈出深色模式”，再说“点击它”。");
            Bar.Activate(); Prompt.Focus();
        }
        void Examples()
        {
            string[] examples=IsDemo ? (Ui.Zh ? new[]{"改成柱状图，图例移到右边","圈出深色模式","点击它","切换成折线图","标题改为本周销售额","图例放下面","重置"}:
                new[]{"Make it a bar chart and move the legend right","Circle dark mode","Click it","Switch to line chart","Title it Weekly sales","Put the legend below","Reset"}) :
                target!=null && target.Arm ? (Ui.Zh ? new[]{"机械臂全部分拣","机械臂把红色方块放到左边","机械臂停止","机械臂重置"} : new[]{"Arm sort the blocks","Arm pick up the coral block","Arm stop","Arm reset"}) :
                Ui.Zh ? new[]{"打开记事本","打开计算器","圈出文件","点击文件","输入你好，世界","标注下一步","向下滚动"} :
                new[]{"Open Notepad","Open Calculator","Circle File","Click File","Type Hello, world","Note Next step","Scroll down"};
            var menu=new ContextMenu { PlacementTarget=Button("Guide"), Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach (string sample in examples) {
                var item=new MenuItem {Header=sample};
                string value=sample;
                item.Click+=(s,e)=>{ Prompt.Text=value; Prompt.CaretIndex=value.Length; Prompt.Focus(); };
                menu.Items.Add(item);
            }
            menu.IsOpen=true;
        }
    }
}
