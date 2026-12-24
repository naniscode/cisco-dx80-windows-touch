using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DX80Bridge {
    internal struct Pt {
        public int X,Y;
        public Pt(int x,int y){ X=x; Y=y; }
    }
    internal sealed class TypeAParser {
        private int x=-1,y=-1,pressure=-1,major=-1;
        private List<Pt> points=new List<Pt>();
        public Action<List<Pt>> Frame;
        private static readonly Regex linePattern=new Regex(@"\b(EV_ABS|EV_SYN)\s+([A-Z0-9_]+)\s+([0-9a-fA-F]{8})\b",RegexOptions.Compiled);
        private void CompleteContact(){
            if (x>=0 && y>=0 && x<=4095 && y<=4095 && ((pressure>0)||(pressure<0&&major>0))) points.Add(new Pt(x,y));
            x=y=pressure=major=-1;
        }
        public void Parse(string line){
            Match m=linePattern.Match(line);
            if(!m.Success) return;
            string code=m.Groups[2].Value;
            uint val;
            if(!UInt32.TryParse(m.Groups[3].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out val)) return;
            int v=unchecked((int)val);
            switch(code){
                case "ABS_MT_POSITION_X": x=v; break;
                case "ABS_MT_POSITION_Y": y=v; break;
                case "ABS_MT_PRESSURE": pressure=v; break;
                case "ABS_MT_TOUCH_MAJOR": major=v;break;
                case "SYN_MT_REPORT": CompleteContact(); break;
                case "SYN_DROPPED": x=y=pressure=major=-1;points.Clear();if(Frame!=null)Frame(new List<Pt>());break;
                case "SYN_REPORT":
                    if(x>=0||y>=0||pressure>=0||major>=0) CompleteContact();
                    if(Frame!=null)Frame(points);
                    points=new List<Pt>();break;
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int x,y; public POINT(int X,int Y){x=X;y=Y;} }
    [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] internal struct POINTER_INFO {
        public uint pointerType,pointerId,frameId,pointerFlags;
        public IntPtr sourceDevice,hwndTarget;
        public POINT ptPixelLocation,ptHimetricLocation,ptPixelLocationRaw,ptHimetricLocationRaw;
        public uint dwTime,historyCount;
        public int InputData;
        public uint dwKeyStates;
        public ulong PerformanceCount;
        public uint ButtonChangeType;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct POINTER_TOUCH_INFO {
        public POINTER_INFO pointerInfo;
        public uint touchFlags,touchMask;
        public RECT rcContact,rcContactRaw;
        public uint orientation,pressure;
    }
    internal static class Win32 {
        [DllImport("user32.dll", SetLastError=true)] internal static extern bool InitializeTouchInjection(uint maxCount,uint mode);
        [DllImport("user32.dll", SetLastError=true)] internal static extern bool InjectTouchInput(uint count,[In] POINTER_TOUCH_INFO[] contacts);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
    }
    internal class Track { public uint Id; public Pt Raw; public POINT Pixel; }
    internal sealed class Injector {
        private readonly int w,h; private List<Track> active=new List<Track>(); private uint nextId=0; private int reported=0;
        public Injector(int width,int height){w=width;h=height;}
        public static POINT Map(Pt p,int w,int h){
            return new POINT((int)Math.Round(p.X*(w-1)/4095.0),(int)Math.Round(p.Y*(h-1)/4095.0));
        }
        private static long Distance(Pt a,Pt b){long dx=a.X-b.X,dy=a.Y-b.Y;return dx*dx+dy*dy;}
        private POINTER_TOUCH_INFO Contact(Track t,uint flags){
            POINTER_TOUCH_INFO p=new POINTER_TOUCH_INFO();
            p.pointerInfo.pointerType=2;p.pointerInfo.pointerId=t.Id;p.pointerInfo.pointerFlags=flags;
            p.pointerInfo.ptPixelLocation=t.Pixel;
            p.touchMask=0; p.rcContact.left=0; p.rcContact.top=0;
            p.rcContact.right=0; p.rcContact.bottom=0;
            return p;
        }
        private void Inject(List<POINTER_TOUCH_INFO> frame){
            if(frame.Count==0)return;
            uint cnt=(uint)frame.Count; POINTER_TOUCH_INFO[] data=frame.ToArray();
            for(int i=0;i<4;i++){
                if(Win32.InjectTouchInput(cnt,data))return;
                int err=Marshal.GetLastWin32Error();if(err==21){Thread.Sleep(2);continue;}
                throw new InvalidOperationException("Windows touch injection failed: "+err+" (frame="+String.Join(",",data.Select(v=>v.pointerInfo.pointerId+":"+v.pointerInfo.pointerFlags.ToString("X")))+", active="+active.Count+")");
            }
            throw new InvalidOperationException("Touch injection remained busy.");
        }
        public void Process(List<Pt> raw){
            if(raw.Count>10)raw=raw.Take(10).ToList();
            List<Track> previous=active;
            List<Track> updated=new List<Track>();
            List<POINTER_TOUCH_INFO> frame=new List<POINTER_TOUCH_INFO>();
            bool[] usedPrev=new bool[previous.Count], usedNext=new bool[raw.Count];
            for(int k=0;k<Math.Min(previous.Count,raw.Count);k++){
                int bp=-1,bn=-1;long best=Int64.MaxValue;
                for(int i=0;i<previous.Count;i++)if(!usedPrev[i])for(int j=0;j<raw.Count;j++)if(!usedNext[j]){
                    long d=Distance(previous[i].Raw,raw[j]);if(d<best){best=d;bp=i;bn=j;}
                }
                if(bp<0)break;
                usedPrev[bp]=true;usedNext[bn]=true;
                Track t=new Track{Id=previous[bp].Id,Raw=raw[bn],Pixel=Map(raw[bn],w,h)};
                updated.Add(t);frame.Add(Contact(t,0x20000|0x2|0x4));
            }
            for(int i=0;i<previous.Count;i++)if(!usedPrev[i])frame.Add(Contact(previous[i],0x40000));
            // A long sequence uses unique pointer IDs; recycle only when no active touch remains.
            for(int j=0;j<raw.Count;j++)if(!usedNext[j]){
                uint free=0; while(previous.Any(v=>v.Id==free)||updated.Any(v=>v.Id==free))free++; if(free>=10)continue; Track t=new Track{Id=free,Raw=raw[j],Pixel=Map(raw[j],w,h)};
                updated.Add(t);frame.Add(Contact(t,0x10000|0x2|0x4));
            }
            Inject(frame);active=updated;if(active.Count==0)nextId=0;
        }
        public void Release(){try{Process(new List<Pt>());}catch{}active.Clear();}
    }
    internal static class Program {
        private static string Serial;
        private static Process child;
        private static readonly object gate=new object();
        private static bool stop=false;
        private static Injector injector;
        private static EventWaitHandle managedStop;
        private static RegisteredWaitHandle stopRegistration;
        private static string Adb {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"platform-tools","adb.exe");}}
        private static ProcessStartInfo Psi(string args){
            return new ProcessStartInfo(Adb,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        }
        private static string ReadAdb(string args){
            using(Process p=Process.Start(Psi("-s "+Serial+" "+args))){
                var outputTask=p.StandardOutput.ReadToEndAsync(); var errorTask=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(7000)){try{p.Kill();}catch{}throw new InvalidOperationException("ADB timed out.");}
                if(p.ExitCode!=0)throw new InvalidOperationException("ADB: "+errorTask.Result.Trim());
                return outputTask.Result;
            }
        }
        private static string FindNode(){
            using(Process p=Process.Start(Psi("-d get-serialno"))){
                var outputTask=p.StandardOutput.ReadToEndAsync(); var errorTask=p.StandardError.ReadToEndAsync(); if(!p.WaitForExit(7000)){try{p.Kill();}catch{}throw new InvalidOperationException("ADB timed out.");} string id=outputTask.Result.Trim(); if(p.ExitCode!=0||!Regex.IsMatch(id,@"^[A-Za-z0-9._-]+$")||id=="unknown")throw new InvalidOperationException("Connect exactly one USB ADB device (DX80), enable USB debugging if needed, and approve its prompt. "+errorTask.Result.Trim());
                Serial=id;
            }
            string model=ReadAdb("shell getprop ro.product.model").Trim();
            if(model!="CP-DX80")throw new InvalidOperationException("Expected Cisco DX80; found "+model);
            string list=ReadAdb("shell getevent -lp");string node=null;
            foreach(string line in list.Split('\n')){
                Match dm=Regex.Match(line,@"add device \d+: (/dev/input/event\d+)");
                if(dm.Success)node=dm.Groups[1].Value;
                if(line.Contains("\"hidg_mtfwd\"")&&node!=null)return node;
            }
            throw new InvalidOperationException("HDMI touch-forwarding input device was not found.");
        }
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        private static void SelfTest(){
            TypeAParser p=new TypeAParser();List<List<Pt>> results=new List<List<Pt>>();
            p.Frame=delegate(List<Pt> points){results.Add(new List<Pt>(points));};
            string[] sample={
                "EV_ABS ABS_MT_PRESSURE 00000001","EV_ABS ABS_MT_TOUCH_MAJOR 0000002d","EV_ABS ABS_MT_POSITION_X 000005a7","EV_ABS ABS_MT_POSITION_Y 00000b27","EV_SYN SYN_MT_REPORT 00000000","EV_SYN SYN_REPORT 00000000",
                "EV_ABS ABS_MT_PRESSURE 00000001","EV_ABS ABS_MT_POSITION_X 00000000","EV_ABS ABS_MT_POSITION_Y 00000000","EV_SYN SYN_MT_REPORT 00000000","EV_ABS ABS_MT_PRESSURE 00000001","EV_ABS ABS_MT_POSITION_X 00000fff","EV_ABS ABS_MT_POSITION_Y 00000fff","EV_SYN SYN_MT_REPORT 00000000","EV_SYN SYN_REPORT 00000000",
                "EV_ABS ABS_MT_PRESSURE 00000000","EV_SYN SYN_MT_REPORT 00000000","EV_SYN SYN_REPORT 00000000"};
            foreach(string line in sample)p.Parse(line);
            Check(results.Count==3&&results[0].Count==1&&results[0][0].X==0x5a7&&results[0][0].Y==0xb27,"single contact parsing");
            Check(results[1].Count==2&&results[2].Count==0,"multi contact / release parsing");
            POINT a=Injector.Map(results[1][0],1920,1080),b=Injector.Map(results[1][1],1920,1080);
            Check(a.x==0&&a.y==0&&b.x==1919&&b.y==1079,"coordinate mapping");
            Console.WriteLine("PASS: single-touch, two-touch, release and monitor-edge mapping; no input injection.");
            Console.WriteLine("Windows struct sizes: "+Marshal.SizeOf(typeof(POINTER_INFO))+"/"+Marshal.SizeOf(typeof(POINTER_TOUCH_INFO)));
        }
        private static void Shutdown(){
            lock(gate){stop=true;if(injector!=null)injector.Release();if(child!=null){try{if(!child.HasExited)child.Kill();}catch{}}}
        }
        public static int Main(string[] args){
            try{
                if(args.Contains("--self-test")){SelfTest();return 0;}
                if(!File.Exists(Adb))throw new InvalidOperationException("ADB is missing.");
                if(args.Contains("--probe")){Console.WriteLine("Confirmed DX80 HDMI input: "+FindNode());return 0;}
                if(!args.Contains("--run")){Console.WriteLine("Use --run to enable touch. Use --probe or --self-test for read-only testing.");return 0;}
                string node=FindNode();
                Win32.SetProcessDPIAware();
                if(Win32.GetSystemMetrics(80)!=1)throw new InvalidOperationException("Multiple displays detected. Reconfigure bridge mapping before enabling touch.");
                int width=Win32.GetSystemMetrics(0),height=Win32.GetSystemMetrics(1);
                if(width<=0||height<=0)throw new InvalidOperationException("No active display.");
                if(!Win32.InitializeTouchInjection(10,1))throw new InvalidOperationException("Cannot initialize Windows touch injection: "+Marshal.GetLastWin32Error());
                injector=new Injector(width,height);
                if(args.Contains("--managed")){managedStop=EventWaitHandle.OpenExisting(@"Local\DX80PortableTouchStop"); stopRegistration=ThreadPool.RegisterWaitForSingleObject(managedStop,delegate(object state,bool timeout){Shutdown();},null,Timeout.Infinite,true);}
                Console.CancelKeyPress+=delegate(object sender,ConsoleCancelEventArgs e){e.Cancel=true;Shutdown();};
                TypeAParser parser=new TypeAParser();
                parser.Frame=delegate(List<Pt> points){lock(gate){if(!stop){if(Win32.GetSystemMetrics(80)!=1||Win32.GetSystemMetrics(0)!=width||Win32.GetSystemMetrics(1)!=height)throw new InvalidOperationException("Display configuration changed. Waiting for a single active display.");injector.Process(points);}}};
                Console.Title="DX80 Touch Bridge - Ctrl+C to stop";
                Console.WriteLine("DX80 touch bridge ACTIVE / "+width+"x"+height+" / HDMI forwarder "+node);
                Console.WriteLine("Touch screen to interact with Windows. Ctrl+C or close this window to stop.");
                if(stop)return 0;
                child=Process.Start(Psi("-s "+Serial+" shell getevent -lt "+node));
                child.ErrorDataReceived+=delegate{};child.BeginErrorReadLine();
                string line;
                while(!stop&&(line=child.StandardOutput.ReadLine())!=null){parser.Parse(line);}
                Shutdown();if(stopRegistration!=null)stopRegistration.Unregister(null);if(managedStop!=null)managedStop.Dispose();return 0;
            }catch(Exception ex){Shutdown();Console.WriteLine("ERROR: "+ex.Message);return 1;}
        }
    }
}

