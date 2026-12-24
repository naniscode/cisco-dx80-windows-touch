using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
class DX80Manager : ApplicationContext {
    readonly NotifyIcon tray; readonly ToolStripMenuItem status,enable;
    readonly System.Windows.Forms.Timer timer;
    readonly EventWaitHandle stopEvent;
    readonly string dir=AppDomain.CurrentDomain.BaseDirectory;
    Process worker;
    bool paused=false, quitting=false;
    DateTime nextAttempt=DateTime.MinValue;
    volatile string workerState="Waiting for DX80 USB connection";
    
    readonly Icon icon;
    DX80Manager(){
        stopEvent=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\DX80PortableTouchStop");
        icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        tray=new NotifyIcon();tray.Icon=icon;tray.Visible=true;tray.Text="DX80 Touch - starting";
        ContextMenuStrip menu=new ContextMenuStrip();
        status=new ToolStripMenuItem("Starting DX80 Touch");status.Enabled=false;
        enable=new ToolStripMenuItem("Pause touch",null,delegate{Toggle();});
        menu.Items.Add(status);menu.Items.Add(new ToolStripSeparator());menu.Items.Add(enable);
        menu.Items.Add("Restart touch",null,delegate{StopWorker();paused=false;nextAttempt=DateTime.MinValue;Tick();});
        menu.Items.Add("Exit (until next sign-in)",null,delegate{ExitThread();});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{tray.ShowBalloonTip(1500,"Cisco DX80 Touch",status.Text,ToolTipIcon.Info);};
        timer=new System.Windows.Forms.Timer();timer.Interval=1000;timer.Tick+=delegate{Tick();};timer.Start();Tick();
    }
    void Publish(string s){
        status.Text=s;
        string caption="DX80 Touch - "+s;tray.Text=caption.Length>63?caption.Substring(0,63):caption;

    }
    void StartWorker(){
        try{
            stopEvent.Reset();
            ProcessStartInfo info=new ProcessStartInfo(Path.Combine(dir,"DX80TouchWorker.exe"),"--run --managed");
            info.UseShellExecute=false;info.CreateNoWindow=true;info.WorkingDirectory=dir;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
            workerState="Connecting to DX80";
            worker=new Process();worker.StartInfo=info;
            worker.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data==null)return;if(e.Data.StartsWith("DX80 touch bridge ACTIVE"))workerState="Touch enabled";else if(e.Data.StartsWith("ERROR:"))workerState="Waiting for connection / retrying";};
            worker.ErrorDataReceived+=delegate{};
            if(!worker.Start())throw new Exception("Unable to start worker.");
            worker.BeginOutputReadLine();worker.BeginErrorReadLine();
        }catch{workerState="Unable to start; retrying";if(worker!=null){worker.Dispose();worker=null;}nextAttempt=DateTime.UtcNow.AddSeconds(5);}
    }
    void Tick(){
        if(quitting)return;
        if(paused){Publish("Paused");return;}
        if(worker!=null && worker.HasExited){worker.Dispose();worker=null;nextAttempt=DateTime.UtcNow.AddSeconds(5);workerState="Waiting for DX80 USB connection";}
        if(worker==null&&DateTime.UtcNow>=nextAttempt)StartWorker();
        enable.Text=paused?"Resume touch":"Pause touch";
        Publish(workerState);
    }
    void StopWorker(){
        if(worker==null)return;
        try{stopEvent.Set();if(!worker.HasExited&&!worker.WaitForExit(3000)){worker.Kill();worker.WaitForExit(1000);}}catch{}
        worker.Dispose();worker=null;
    }
    void Toggle(){
        if(!paused){paused=true;StopWorker();Publish("Paused");enable.Text="Resume touch";}
        else{paused=false;nextAttempt=DateTime.MinValue;Tick();}
    }
    protected override void ExitThreadCore(){
        if(quitting)return;quitting=true;timer.Stop();StopWorker();tray.Visible=false;tray.Dispose();stopEvent.Dispose();base.ExitThreadCore();
    }
    [STAThread] static void Main(){
        bool initial;
        using(Mutex mutex=new Mutex(true,@"Local\DX80PortableTouchManager",out initial)){
            if(!initial)return;
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(DX80Manager app=new DX80Manager()){Application.Run(app);}
        }
    }
}

