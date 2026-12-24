using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

internal static class Device {
    internal static readonly string Root=FindRoot();
    internal static readonly string Adb=Path.Combine(Root,"platform-tools","adb.exe");
    static string FindRoot(){return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');}
    static readonly object serialGate=new object();
    static string serialCache;
    static DateTime verifiedAt=DateTime.MinValue;
    internal static bool ValidSerial(string value){return !string.IsNullOrEmpty(value)&&value!="unknown"&&Regex.IsMatch(value,@"^[A-Za-z0-9._-]{1,80}$");}
    internal static bool IsDx80(string model){return model.Trim()=="CP-DX80";}
    static string RawAdb(string args){
        using(var p=new Process{StartInfo=new ProcessStartInfo(Adb,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}}){
            if(!p.Start())throw new IOException("ADB could not start");var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(4500)){try{p.Kill();}catch{}throw new TimeoutException("ADB unavailable");}
            if(!o.Wait(1000)||!e.Wait(1000)||p.ExitCode!=0)throw new IOException("Connect exactly one authorized USB DX80.");
            return o.Result.Trim();
        }
    }
    static string Serial{get{lock(serialGate){
        if(ValidSerial(serialCache)&&(DateTime.UtcNow-verifiedAt).TotalSeconds<2)return serialCache;
        string id=RawAdb("-d get-serialno");if(!ValidSerial(id))throw new IOException("Connect exactly one authorized USB DX80.");
        if(!IsDx80(RawAdb("-s "+id+" shell getprop ro.product.model")))throw new IOException("Only Cisco CP-DX80 is supported.");
        serialCache=id;verifiedAt=DateTime.UtcNow;return id;
    }}}
    internal static Process Make(string args) {
        return new Process { StartInfo = new ProcessStartInfo(Adb,"-s "+Serial+" "+args) {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
        }};
    }
    internal static string Query(string args,int milliseconds=6500) {
        using(var p=Make(args)) {
            if(!p.Start()) throw new IOException("ADB could not start");
            var stdout=p.StandardOutput.ReadToEndAsync();
            var stderr=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(milliseconds)) { try {p.Kill();} catch{} throw new TimeoutException("DX80 did not respond");}
            if(!stdout.Wait(1000)||!stderr.Wait(1000)||p.ExitCode!=0) throw new IOException("DX80 command unavailable");
            return stdout.Result;
        }
    }
    internal static int State() {
        string v=Query("shell cat /sys/class/backlight/display0/actual_brightness").Trim();
        int n;
        if(!Int32.TryParse(v,out n)||n<0||n>255) throw new IOException("Backlight status unavailable");
        return n==0?0:1;
    }

    internal static int Led() {
        string v=Query("shell cat /sys/class/leds/lcd-backlight/brightness").Trim();
        int n;if(!Int32.TryParse(v,out n)||n<0||n>255)throw new IOException("LED backlight status unavailable");
        return n;
    }
    private static int ConfigBrightness() {
        string s=Query("shell \"content query --uri content://settings/system --projection name:value --where \\\"name=\\\\\\\"screen_brightness\\\\\\\"\\\"\"");
        Match m=Regex.Match(s,@"value=(\d+)");int v;
        if(!m.Success||!Int32.TryParse(m.Groups[1].Value,out v)||v<0||v>255)throw new IOException("Stored brightness unavailable");
        return v;
    }
    private static void WriteBrightness(int raw) {
        Query("shell \"content update --uri content://settings/system --bind value:i:"+raw+" --where \\\"name=\\\\\\\"screen_brightness\\\\\\\"\\\"\"");
    }
    internal static int Percent(int raw){return (int)Math.Round(raw*100.0/255);}
    internal static bool Brightness(int percent) {
        percent=Math.Min(100,Math.Max(10,percent));int raw=(int)Math.Round(percent*255.0/100);
        using(var m=new Mutex(false,@"Local\DX80PortableScreenCommand")){
            bool locked=false;
            try{
                try{locked=m.WaitOne(4000);}catch(AbandonedMutexException){locked=true;}
                if(!locked||State()!=1)return false;
                int old=ConfigBrightness();
                WriteBrightness(raw);
                for(int i=0;i<12;i++){Thread.Sleep(250); if(Math.Abs(Led()-raw)<=4)return true;}
                WriteBrightness(old);return false;
            } finally{if(locked)m.ReleaseMutex();}
        }
    }
    internal static bool Rearm(){
        using(var m=new Mutex(false,@"Local\DX80PortableScreenCommand")){
            bool locked=false,switched=false;
            try{
                try{locked=m.WaitOne(4000);}catch(AbandonedMutexException){locked=true;}
                if(!locked||State()!=1)return false;
                Query("shell am start -a android.settings.DISPLAY_SETTINGS");switched=true;Thread.Sleep(900);
                string ui=Query("shell uiautomator dump /dev/tty",12000);
                if(!ui.Contains("android.widget.SeekBar")){
                    Match b=Regex.Match(ui,@"<node [^>]*text=""Brightness""[^>]*bounds=""\[(\d+),(\d+)\]\[(\d+),(\d+)\]""");
                    if(!b.Success||!ui.Contains("com.android.settings"))return false;
                    int x=(Int32.Parse(b.Groups[1].Value)+Int32.Parse(b.Groups[3].Value))/2;
                    int y=(Int32.Parse(b.Groups[2].Value)+Int32.Parse(b.Groups[4].Value))/2;
                    Query("shell input tap "+x+" "+y);Thread.Sleep(600);
                    ui=Query("shell uiautomator dump /dev/tty",12000);
                }
                return ui.Contains("android.widget.SeekBar")&&ui.Contains("com.android.settings");
            }finally{
                if(switched)try{Query("shell am start -a com.cisco.HDMI_PREVIEW -n com.cisco.monitor/.Monitor");}catch{}
                if(locked)m.ReleaseMutex();
            }
        }
    }

    internal static string PowerPath() {
        string all=Query("shell getevent -p");
        var m=Regex.Match(all,@"add device \d+: (/dev/input/event\d+)\s+name:\s+""twl6030_pwrbutton""");
        if(!m.Success) throw new IOException("Physical power button not detected");
        return m.Groups[1].Value;
    }
    internal static bool Set(bool on) {
        using(var mutex=new Mutex(false,@"Local\DX80PortableScreenCommand")) {
            bool taken=false;
            try {
                try {taken=mutex.WaitOne(3000);} catch(AbandonedMutexException){taken=true;}
                if(!taken) return false;
                string command=on?"on":"off";
                string result=Query("shell \"printf \\\"cius screen "+command+"\\nexit\\n\\\" | debugsh\"");
                if(result.IndexOf("Error Processing",StringComparison.OrdinalIgnoreCase)>=0||result.IndexOf("Another debugsh",StringComparison.OrdinalIgnoreCase)>=0) return false;
                for(int i=0;i<10;i++){Thread.Sleep(250); if(State()==(on?1:0)) return true;}
                return false;
            } finally {if(taken)mutex.ReleaseMutex();}
        }
    }
}
internal sealed class Press {
    double start=-1; int before=-1;
    internal static bool TryEvent(string line,out double seconds,out int val) {
        seconds=0;val=0;
        Match m=Regex.Match(line??"",@"\[\s*(\d+(?:\.\d+)?)\]\s+(?:/dev/input/event\d+:\s*)?0001\s+006b\s+(0000000[012])\s*$",RegexOptions.IgnoreCase);
        return m.Success&&Double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)&&Int32.TryParse(m.Groups[2].Value,out val);
    }
    internal int Accept(double now,int value,int state) {
        if(value==1){start=now;before=state;return -1;}
        if(value!=0||start<0)return -1;
        double duration=now-start; int old=before;start=-1;before=-1;
        return duration>=0.020&&duration<=0.45&&old>=0?1-old:-1;
    }
}

internal sealed class BrightnessWindow:Form {
    readonly TrackBar slider;
    readonly Label number, status;
    readonly Button apply, restore, rearm;
    readonly System.Windows.Forms.Timer refresh;
    bool setting, internalUpdate;
    int last=-1;
    internal BrightnessWindow(){
        Text="Cisco DX80 | Brightness"; ClientSize=new Size(374,205); FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=true;StartPosition=FormStartPosition.CenterScreen;TopMost=true;
        BackColor=Color.FromArgb(19,22,25);ForeColor=Color.Gainsboro;Font=new Font("Segoe UI",10);
        var title=new Label{Text="PHYSICAL BACKLIGHT",ForeColor=Color.FromArgb(135,158,166),Left=18,Top=12,Width=245,Height=30,Font=new Font("Segoe UI Semibold",10)};
        number=new Label{Text="--%",ForeColor=Color.White,Left=240,Top=8,Width=110,Height=44,Font=new Font("Segoe UI Semibold",24),TextAlign=ContentAlignment.MiddleRight};
        slider=new TrackBar{Left=12,Top=55,Width=350,Height=45,Minimum=10,Maximum=100,Value=100,TickFrequency=10,SmallChange=5,LargeChange=10,BackColor=BackColor};
        status=new Label{Left=18,Top=110,Width=340,Height=42,Text="Checking LED backlight…",ForeColor=Color.FromArgb(135,158,166)};
        apply=ButtonAt("Apply",18,155,99);restore=ButtonAt("100%",126,155,99);rearm=ButtonAt("Re-arm link",234,155,122);
        Controls.AddRange(new Control[]{title,number,slider,status,apply,restore,rearm});
        slider.ValueChanged+=delegate{if(!internalUpdate){number.Text=slider.Value+"%";status.Text="Release slider or press Apply to set."; }};
        slider.MouseUp+=delegate{Apply();};slider.KeyUp+=delegate{Apply();};apply.Click+=delegate{Apply();};
        restore.Click+=delegate{slider.Value=100;Apply();};
        rearm.Click+=delegate{Run(true);};
        refresh=new System.Windows.Forms.Timer{Interval=2000};refresh.Tick+=delegate{if(Visible&&!setting)ReadAsync();};refresh.Start();
        Shown+=delegate{ReadAsync();};
        FormClosing+=delegate(object o,FormClosingEventArgs args){if(args.CloseReason==CloseReason.UserClosing){args.Cancel=true;Hide();}};
    }
    Button ButtonAt(string caption,int x,int y,int w){
        var b=new Button{Text=caption,Left=x,Top=y,Width=w,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(38,43,49),ForeColor=Color.White};
        b.FlatAppearance.BorderColor=Color.FromArgb(64,74,80);return b;
    }
    void ReadAsync(){
        if(setting||!IsHandleCreated)return;setting=true;
        ThreadPool.QueueUserWorkItem(delegate{int raw=-1;try{raw=Device.Led();}catch{}
            try{BeginInvoke((Action)delegate{setting=false;if(raw>0){int pct=Math.Max(10,Device.Percent(raw));if(last!=pct){last=pct;internalUpdate=true;slider.Value=pct;number.Text=pct+"%";internalUpdate=false;status.Text="Physical LED backlight verified.";}slider.Enabled=true;apply.Enabled=true;restore.Enabled=true;}else{status.Text=raw==0?"Screen is off. Press power to wake.":"DX80 USB unavailable.";slider.Enabled=false;apply.Enabled=false;restore.Enabled=false;}});}catch{}
        });
    }
    void Apply(){if(setting||!slider.Enabled)return;Run(false);}
    void Run(bool arm){
        if(setting)return;setting=true;int value=slider.Value;slider.Enabled=apply.Enabled=restore.Enabled=rearm.Enabled=false;
        status.Text=arm?"Briefly reconnecting Android brightness control…":"Applying physical brightness…";
        ThreadPool.QueueUserWorkItem(delegate{bool ok=false;int raw=-1;try{ok=arm?Device.Rearm():Device.Brightness(value);raw=Device.Led();}catch{}
            try{BeginInvoke((Action)delegate{setting=false;rearm.Enabled=true;slider.Enabled=apply.Enabled=restore.Enabled=raw>0;
                if(raw>0){last=Math.Max(10,Device.Percent(raw));internalUpdate=true;slider.Value=last;number.Text=last+"%";internalUpdate=false;}
                status.Text=ok?(arm?"Link re-armed. Adjust the slider.":"Physical LED backlight verified."):(raw==0?"Screen is off. Press power to wake.":"Not confirmed. Re-arm the brightness link and retry.");});}catch{}
        });
    }
}


internal sealed class TouchSupervisor:IDisposable {
    readonly EventWaitHandle stopEvent=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\DX80PortableTouchStop");
    Process worker;
    bool paused,disposed;
    volatile string state="Connecting to USB";
    DateTime next=DateTime.MinValue;
    internal string State {get{return paused?"Paused":state;}}
    internal bool Paused {get{return paused;}}
    internal void Tick(){
        if(disposed||paused)return;
        if(worker!=null&&worker.HasExited){worker.Dispose();worker=null;state="Waiting for DX80 USB";next=DateTime.UtcNow.AddSeconds(5);}
        if(worker==null&&DateTime.UtcNow>=next)Start();
    }
    void Start(){
        try{
            stopEvent.Reset();string path=Path.Combine(Device.Root,"DX80TouchWorker.exe");
            var info=new ProcessStartInfo(path,"--run --managed"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Device.Root,RedirectStandardOutput=true,RedirectStandardError=true};
            worker=new Process{StartInfo=info};state="Connecting to DX80";
            worker.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data==null)return;if(e.Data.StartsWith("DX80 touch bridge ACTIVE"))state="Touch enabled";else if(e.Data.StartsWith("ERROR:"))state="Waiting for connection / retrying";};
            worker.ErrorDataReceived+=delegate{};if(!worker.Start())throw new IOException("Touch worker did not start");
            worker.BeginOutputReadLine();worker.BeginErrorReadLine();
        }catch{state="Unable to start; retrying";if(worker!=null){worker.Dispose();worker=null;}next=DateTime.UtcNow.AddSeconds(5);}
    }
    void Stop(){
        if(worker==null)return;
        try{stopEvent.Set();if(!worker.HasExited&&!worker.WaitForExit(3000)){worker.Kill();worker.WaitForExit(1000);}}catch{}
        worker.Dispose();worker=null;
    }
    internal void Toggle(){if(!paused){paused=true;Stop();}else{paused=false;next=DateTime.MinValue;Tick();}}
    internal void Restart(){Stop();paused=false;next=DateTime.MinValue;Tick();}
    public void Dispose(){if(disposed)return;disposed=true;Stop();stopEvent.Dispose();}
}

internal sealed class TrayApp:ApplicationContext {
    readonly NotifyIcon tray;
    readonly ToolStripMenuItem status,powerEnabled,touchStatus,touchToggle;
    readonly TouchSupervisor touch=new TouchSupervisor();
    readonly EventWaitHandle showEvent=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DX80PortableControlCenterShow");
    readonly System.Windows.Forms.Timer timer;
    readonly object gate=new object();
    volatile bool closing,enabled=true,busy;
    volatile int cache=-1;
    volatile string message="Connecting";
    Process reader; Thread listener,poll;
    string last="";
    readonly string dir=Device.Root;
    readonly Icon icon;
    BrightnessWindow brightness;
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    static Icon MakeIcon(){
        using(var b=new Bitmap(32,32))
        using(var g=Graphics.FromImage(b)){
            g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(Color.WhiteSmoke,2.7f)){p.StartCap=p.EndCap=LineCap.Round;g.DrawArc(p,6,5,20,22,-52,284);g.DrawLine(p,16,3,16,15);}
            IntPtr h=b.GetHicon();try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}
        }
    }
    internal TrayApp() {
        try{icon=new Icon(Path.Combine(Device.Root,"DX80Touch.ico"));}catch{icon=MakeIcon();} tray=new NotifyIcon{Icon=icon,Visible=true,Text="Cisco DX80 Control Center"};
        var menu=new ContextMenuStrip();
        status=new ToolStripMenuItem("Display: Connecting…"){Enabled=false}; menu.Items.Add(status);
        touchStatus=new ToolStripMenuItem("Touch: Connecting…"){Enabled=false};menu.Items.Add(touchStatus);menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open brightness slider",null,delegate{ShowBrightness();});
        touchToggle=new ToolStripMenuItem("Pause touch",null,delegate{touch.Toggle();Publish();});menu.Items.Add(touchToggle);
        menu.Items.Add("Restart touch",null,delegate{touch.Restart();Publish();});menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Screen on",null,delegate{StartSet(1);});
        menu.Items.Add("Screen off",null,delegate{StartSet(0);});
        menu.Items.Add("Toggle screen",null,delegate{if(cache>=0)StartSet(1-cache);});
        menu.Items.Add(new ToolStripSeparator());
        powerEnabled=new ToolStripMenuItem("Short power press toggles screen"){Checked=true,CheckOnClick=true};
        powerEnabled.CheckedChanged+=delegate{enabled=powerEnabled.Checked;};menu.Items.Add(powerEnabled);
        menu.Items.Add("Exit DX80 controls (restore screen)",null,delegate{ExitThread();});tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{ShowBrightness();};
        timer=new System.Windows.Forms.Timer{Interval=500};timer.Tick+=delegate{touch.Tick();if(showEvent.WaitOne(0))ShowBrightness();Publish();};timer.Start();touch.Tick();
        listener=new Thread(Listen){IsBackground=true};listener.Start();
        poll=new Thread(Poll){IsBackground=true};poll.Start();
    }
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    void ShowBrightness(){
        if(brightness==null||brightness.IsDisposed)brightness=new BrightnessWindow();
        brightness.Show();brightness.WindowState=FormWindowState.Normal;ShowWindow(brightness.Handle,1);brightness.BringToFront();brightness.Activate();
        try{File.WriteAllText(Path.Combine(dir,"ControlCenter.window.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" Widget visibility="+IsWindowVisible(brightness.Handle)+Environment.NewLine);}catch{}
    }
    internal void OpenBrightness(){ShowBrightness();}
    void Publish(){
        string s=message;
        if(!busy&&cache>=0)s=(cache==1?"Screen ON":"Screen OFF")+(enabled?" | Power button armed":" | Button mapping paused");
        status.Text="Display: "+s; touchStatus.Text="Touch: "+touch.State;touchToggle.Text=touch.Paused?"Resume touch":"Pause touch";
        string caption="DX80: "+s+" | "+touch.State;tray.Text=caption.Length>63?caption.Substring(0,63):caption;
        string both=s+" | "+touch.State;if(both!=last){last=both;try{File.WriteAllText(Path.Combine(dir,"ControlCenter.status.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+both+Environment.NewLine);File.WriteAllText(Path.Combine(Device.Root,"TouchManager.status.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+touch.State+Environment.NewLine);}catch{}}
    }
    void StartSet(int desired){
        if(closing||desired<0)return;
        lock(gate){if(busy)return;busy=true;}
        ThreadPool.QueueUserWorkItem(delegate{
            try{message=desired==0?"Turning screen off":"Turning screen on";if(Device.Set(desired==1)){cache=desired;message="Screen command verified";}else{cache=-1;message="Screen command not confirmed";}}
            catch{cache=-1;message="Screen command unavailable";}
            finally{busy=false;}
        });
    }
    void Poll(){
        while(!closing){
            if(!busy)try{cache=Device.State();message="Connected";}catch{cache=-1;message="Waiting for DX80";}
            for(int i=0;i<10&&!closing;i++)Thread.Sleep(150);
        }
    }
    void Listen(){
        while(!closing){
            Process proc=null;
            try{
                var path=Device.PowerPath();proc=Device.Make("shell getevent -t "+path);
                proc.ErrorDataReceived+=delegate{}; if(!proc.Start())throw new IOException();
                lock(gate){if(closing){proc.Kill();return;}reader=proc;}proc.BeginErrorReadLine();
                var press=new Press();string line;
                while(!closing&&(line=proc.StandardOutput.ReadLine())!=null){
                    double now;int val;if(!Press.TryEvent(line,out now,out val))continue;
                    int desired=press.Accept(now,val,cache);
                    if(enabled&&desired>=0)StartSet(desired);
                }
            }catch{}finally{
                lock(gate){if(reader==proc)reader=null;}
                if(proc!=null){try{if(!proc.HasExited)proc.Kill();}catch{}proc.Dispose();}
            }
            for(int i=0;i<10&&!closing;i++)Thread.Sleep(500);
        }
    }
    protected override void ExitThreadCore(){
        if(closing)return;closing=true;enabled=false;timer.Stop();
        lock(gate){if(reader!=null)try{if(!reader.HasExited)reader.Kill();}catch{}}
        try{if(cache==0)Device.Set(true);}catch{}
        touch.Dispose();showEvent.Dispose();if(brightness!=null)brightness.Dispose();tray.Visible=false;tray.Dispose();icon.Dispose();
        base.ExitThreadCore();
    }
}
internal static class Program {
    [STAThread]static int Main(string[] a){
        if(a.Contains("--self-test")){
            double t=0;int v=0;var p=new Press();bool ok=Device.ValidSerial("test-01")&&!Device.ValidSerial("unknown")&&!Device.ValidSerial("bad;cmd")&&Device.IsDx80("CP-DX80")&&!Device.IsDx80("SHIELD Portable")&&Press.TryEvent("[ 123.100000] 0001 006b 00000001",out t,out v)&&v==1;
            ok&=p.Accept(t,v,1)==-1&&p.Accept(t+0.1,0,1)==0;
            ok&=p.Accept(t,1,0)==-1&&p.Accept(t+0.1,0,1)==1;
            ok&=p.Accept(t,1,1)==-1&&p.Accept(t+1,0,1)==-1;
            ok&=!Press.TryEvent("[ 123.1] 0001 0071 00000001",out t,out v);Console.WriteLine(ok?"PASS: short/long, wake, wrong-key guards":"FAIL");return ok?0:1;
        }
        try {
            if(a.Contains("--status")){Console.WriteLine("DX80 backlight: "+(Device.State()==1?"ON":"OFF")+"\nPower input: "+Device.PowerPath());return 0;}
            if(a.Contains("--on")||a.Contains("--off"))return Device.Set(a.Contains("--on"))?0:2;
            if(a.Contains("--brightness-status")){Console.WriteLine(Device.Percent(Device.Led())+"%");return 0;}
            if(a.Contains("--rearm"))return Device.Rearm()?0:2;
            if(a.Contains("--brighter")||a.Contains("--dimmer"))return Device.Brightness(Device.Percent(Device.Led())+(a.Contains("--brighter")?5:-5))?0:2;
            var arg=a.FirstOrDefault(x=>x.StartsWith("--brightness="));if(arg!=null){int pct;if(!Int32.TryParse(arg.Substring(13),out pct)||pct<10||pct>100)return 4;return Device.Brightness(pct)?0:2;}
        }catch(Exception ex){Console.WriteLine(ex.Message);return 3;}
        bool created;using(var mutex=new Mutex(true,@"Local\DX80PortableControlCenter",out created)){
            if(!created){if(!a.Contains("--background"))using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DX80PortableControlCenterShow"))ev.Set();return 0;}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var app=new TrayApp()){if(!a.Contains("--background"))app.OpenBrightness();Application.Run(app);}
        }return 0;
    }
}
