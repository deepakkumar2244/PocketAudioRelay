using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using QRCoder;

[assembly: System.Reflection.AssemblyCompany("DUOD Studio")]
[assembly: System.Reflection.AssemblyProduct("Pocket Audio Relay")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.0")]
sealed class AudioRelay : Form {
 const int Port=49825;
 static readonly Guid Pcm=new Guid("00000001-0000-0010-8000-00aa00389b71");
 static readonly Guid Float=new Guid("00000003-0000-0010-8000-00aa00389b71");
 readonly ComboBox addresses=new ComboBox();
 readonly TextBox pairing=new TextBox();
 readonly Label state=new Label(), endpoint=new Label();
 readonly Button start=new Button(), stop=new Button(), refresh=new Button();
 readonly CheckBox tone=new CheckBox();
 readonly FlowLayoutPanel qrCard=new FlowLayoutPanel();
 readonly PictureBox qrImage=new PictureBox();
 Relay active;
 class Address {
  public IPAddress IP; public IPAddress Mask; public string Interface;
  public override string ToString(){return IP+"   ("+Interface+")";}
  public bool SameSubnet(IPAddress ip){
   byte[] a=IP.GetAddressBytes(), b=ip.GetAddressBytes(), m=Mask.GetAddressBytes();
   return b.Length==4 && Enumerable.Range(0,4).All(i=>(a[i]&m[i])==(b[i]&m[i]));
  }
 }
 class Relay {
  public TcpListener Server; public TcpClient Client; public volatile bool Stopping;
  public readonly object Sync=new object();
  public BlockingCollection<byte[]> Queue=new BlockingCollection<byte[]>(12);
  public string Code; public Address Local; public bool Tone; public WasapiLoopbackCapture Capture;
  public int Rate, Channels;
  public void Stop(){
   Stopping=true;
   try{Server.Stop();}catch{}
   lock(Sync){if(Client!=null)try{Client.Close();}catch{}}
  }
 }
 public static void Run(string[] args) {
  if(args.Length==2 && args[0]=="--self-test"){SelfTest(args[1]);return;}
  if(args.Length==2 && args[0]=="--qr-test"){
   using(var bitmap=MakeQr(IPAddress.Parse("192.168.1.29"),"AB12CD34EF56"))bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
   return;
  }
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if (SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast) using (var splash=new StudioSplash()) splash.ShowDialog();
  Application.Run(new AudioRelay());
 }
 AudioRelay(){
  Text="Pocket Audio Relay"; ClientSize=new Size(595,Math.Min(690,Screen.PrimaryScreen.WorkingArea.Height-85)); MinimumSize=new Size(520,465);
  StartPosition=FormStartPosition.CenterScreen; BackColor=Color.FromArgb(243,246,250);
  Font=new Font("Segoe UI",10); AutoScaleMode=AutoScaleMode.Dpi;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=1,RowCount=0,AutoScroll=true};
  Controls.Add(layout);
  bool hc=SystemInformation.HighContrast;
  var input=hc?SystemColors.Window:Color.White;
  var ink=hc?SystemColors.WindowText:Color.FromArgb(25,32,49);
  var accent=hc?ink:Color.FromArgb(38,69,155);
  BackColor=hc?SystemColors.Window:Color.FromArgb(246,247,251);ForeColor=ink;
  var badge=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,6)};
  badge.Controls.Add(new StudioMark{Size=new Size(110,40),ForeColor=ink,AccessibleName="DUOD Studio logo"});
  badge.Controls.Add(new Label{Text="DUOD Studio   /   WINDOWS TRANSMITTER",ForeColor=accent,Font=new Font("Segoe UI",9,FontStyle.Bold),AutoSize=true,Margin=new Padding(12,13,0,0)});
  Add(layout,badge);
  Add(layout,new Label{Text="Pocket Audio Relay",Font=new Font("Segoe UI",22,FontStyle.Bold),AutoSize=true,ForeColor=ink});
  Add(layout,new Label{Text="Listen to this PC through your Android phone.",AutoSize=true,Margin=new Padding(3,0,3,14)});
  Add(layout,new Label{Text="PC local IPv4   /   Port 49825",AutoSize=true});
  addresses.DropDownStyle=ComboBoxStyle.DropDownList; addresses.Width=425; Add(layout,addresses);
  refresh.Text="Refresh networks"; refresh.AutoSize=true; refresh.Click+=(s,e)=>RefreshNetworks(); Add(layout,refresh);
  Add(layout,new Label{Text="Pairing code   /   changes each session",AutoSize=true,Margin=new Padding(3,10,3,0)});
  pairing.ReadOnly=true; pairing.Width=190; pairing.Font=new Font("Consolas",14); pairing.Text="-"; Add(layout,pairing);
  endpoint.AutoSize=true; endpoint.MaximumSize=new Size(490,0); endpoint.Margin=new Padding(3,9,3,0); Add(layout,endpoint);
  tone.Text="Test tone only (leave off for PC audio)"; tone.AutoSize=true; Add(layout,tone);
  var buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,8,0,0)};
  start.Text="Start sharing"; stop.Text="Stop"; start.AutoSize=stop.AutoSize=true; stop.Enabled=false;
  start.Click+=(s,e)=>StartRelay(); stop.Click+=(s,e)=>StopRelay(); buttons.Controls.Add(start); buttons.Controls.Add(stop); Add(layout,buttons);
  state.Text="Idle"; state.AutoSize=true; state.MaximumSize=new Size(475,0); Add(layout,state);
  qrCard.AutoSize=true;qrCard.WrapContents=false;qrCard.FlowDirection=FlowDirection.LeftToRight;
  qrCard.Margin=new Padding(3,9,3,0);qrCard.Padding=new Padding(8);qrCard.BackColor=input;qrCard.Visible=false;
  qrImage.SizeMode=PictureBoxSizeMode.AutoSize;qrImage.TabStop=false;qrImage.AccessibleName="Current session pairing QR code";
  qrCard.Controls.Add(qrImage);
  qrCard.Controls.Add(new Label{Text="Pair with your phone\n\nOpen PocketAudioTraches on Android,\nthen tap Scan Windows QR.",AutoSize=true,Margin=new Padding(10,18,0,0),ForeColor=ink});
  Add(layout,qrCard);
  Add(layout,new Label{Text="One phone at a time. Use only a trusted private Wi-Fi or hotspot: audio is not encrypted. Connect earbuds to the phone.",AutoSize=true,MaximumSize=new Size(475,0),Margin=new Padding(3,8,3,0)});
  state.Font=new Font("Segoe UI",10,FontStyle.Bold);state.ForeColor=accent;
  foreach(Control c in layout.Controls.Cast<Control>().Concat(buttons.Controls.Cast<Control>())){
   if(c is Button){var b=(Button)c;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=accent;b.Padding=new Padding(8,3,8,3);b.BackColor=b==start&&!hc?accent:input;b.ForeColor=b==start&&!hc?Color.White:ink;}
   else if(c is ComboBox || c is TextBox){c.BackColor=input;c.ForeColor=ink;}
  }
  AcceptButton=start;
  FormClosing+=(s,e)=>StopRelay(); RefreshNetworks();
 }
 static void Add(TableLayoutPanel panel,Control c){int row=panel.RowCount++; panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(c,0,row);}
 static IEnumerable<Address> FindNetworks(){
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up && (x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 || x.NetworkInterfaceType==NetworkInterfaceType.Ethernet || x.NetworkInterfaceType==NetworkInterfaceType.GigabitEthernet))){
   foreach(var ip in nic.GetIPProperties().UnicastAddresses.Where(x=>x.Address.AddressFamily==AddressFamily.InterNetwork && x.IPv4Mask!=null)){
    byte[] b=ip.Address.GetAddressBytes();
    if(b[0]==10 || (b[0]==192 && b[1]==168) || (b[0]==172 && b[1]>=16 && b[1]<=31))
     yield return new Address{IP=ip.Address,Mask=ip.IPv4Mask,Interface=nic.Name};
   }
  }
 }
 void RefreshNetworks(){
  addresses.Items.Clear();
  foreach(var address in FindNetworks().OrderBy(a=>a.Interface.StartsWith("vEthernet",StringComparison.OrdinalIgnoreCase) || a.Interface.IndexOf("Virtual",StringComparison.OrdinalIgnoreCase)>=0))addresses.Items.Add(address);
  if(addresses.Items.Count>0)addresses.SelectedIndex=0;
  start.Enabled=addresses.Items.Count>0;
  state.Text=start.Enabled?"Ready. Select the IP your phone can reach.":"No private IPv4 found. Connect to the phone hotspot or the same router, then refresh.";
  try{using(var en=new MMDeviceEnumerator())using(var dev=en.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)){endpoint.Text="Windows output: "+dev.FriendlyName;}}
  catch{endpoint.Text="No Windows audio output found. Enable an output or use a trusted virtual audio output, then refresh.";}
 }
 static string Code(){byte[] b=new byte[6];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return BitConverter.ToString(b).Replace("-","");}
 static Bitmap MakeQr(IPAddress ip,string code){
  string payload=String.Format(CultureInfo.InvariantCulture,"PAR1|{0}|{1}|{2}",ip,Port,code);
  using(var generator=new QRCodeGenerator())
  using(var data=generator.CreateQrCode(payload,QRCodeGenerator.ECCLevel.M))
  using(var qr=new QRCode(data))return qr.GetGraphic(5,Color.Black,Color.White,true);
 }
 void ClearQr(){
  var old=qrImage.Image;qrImage.Image=null;qrCard.Visible=false;
  if(old!=null)old.Dispose();
 }
 void StartRelay(){
  ClearQr();
  var address=addresses.SelectedItem as Address;if(address==null)return;
  var r=new Relay{Code=Code(),Local=address,Tone=tone.Checked};
  try {
   InitAudio(r);
   r.Server=new TcpListener(address.IP,Port);r.Server.Start(3);
   qrImage.Image=MakeQr(address.IP,r.Code);qrCard.Visible=true;
   active=r;pairing.Text=r.Code; start.Enabled=refresh.Enabled=addresses.Enabled=tone.Enabled=false;stop.Enabled=true;
   state.Text="Waiting for your phone…";
   new Thread(()=>Serve(r,msg=>Post(r,msg))){IsBackground=true,Name="Pocket Audio Relay"}.Start();
  }catch(Exception ex){
   StopRelay();
   if(r.Capture!=null)r.Capture.Dispose();
   if(r.Server!=null)r.Stop();
   state.Text="Cannot start: "+ex.Message+" Check your Windows audio output or try the test tone.";
  }
 }
 void Post(Relay r,string msg){
  if(IsDisposed || Disposing)return;
  try{BeginInvoke(new Action(()=>{if(ReferenceEquals(active,r)){if(msg.StartsWith("Listener stopped:",StringComparison.Ordinal))StopRelay();state.Text=msg;}}));}catch(InvalidOperationException){}
 }
 void StopRelay(){
  var r=active; active=null; ClearQr();
  if(r!=null)r.Stop();
  state.Text="Stopped."; pairing.Text="-"; stop.Enabled=false;refresh.Enabled=addresses.Enabled=tone.Enabled=true;start.Enabled=addresses.Items.Count>0;
 }
 static void InitAudio(Relay r){
  if(r.Tone){r.Rate=48000;r.Channels=2;return;}
  r.Capture=new WasapiLoopbackCapture(); var fmt=r.Capture.WaveFormat;
  r.Rate=fmt.SampleRate;r.Channels=fmt.Channels==1?1:2;
  var ext=fmt as WaveFormatExtensible;
  bool isFloat=fmt.Encoding==WaveFormatEncoding.IeeeFloat || (ext!=null && ext.SubFormat==Float);
  bool isPcm=fmt.Encoding==WaveFormatEncoding.Pcm || (ext!=null && ext.SubFormat==Pcm);
  int bits=fmt.BitsPerSample, n=fmt.Channels;
  if(r.Rate<8000 || r.Rate>192000 || n<1 || !(isFloat && bits==32 || isPcm && (bits==16 || bits==24 || bits==32)))
    throw new InvalidOperationException("Unsupported output format: "+fmt);
  r.Capture.DataAvailable+=(s,e)=>{
   if(e.BytesRecorded<=0 || r.Stopping)return;
   var buf=ConvertPcm(e.Buffer,e.BytesRecorded,n,bits,isFloat,r.Channels);
   if(buf.Length==0)return;
   byte[] old;
   if(!r.Queue.TryAdd(buf)){r.Queue.TryTake(out old);r.Queue.TryAdd(buf);}
  };
 }
 static int Sample(byte[] b,int o,int bits,bool f){
  if(f){float x=BitConverter.ToSingle(b,o);if(float.IsNaN(x))return 0;return (int)(Math.Max(-1f,Math.Min(1f,x))*32767);}
  if(bits==16)return (short)(b[o]|(b[o+1]<<8));
  if(bits==24)return (short)(b[o+1]|(b[o+2]<<8));
  return (short)(b[o+2]|(b[o+3]<<8));
 }
 static byte[] ConvertPcm(byte[] b,int len,int n,int bits,bool f,int channels){
  int k=bits/8, frames=len/(k*n);
  if(!f && bits==16 && n==channels){var copy=new byte[frames*n*2];Buffer.BlockCopy(b,0,copy,0,copy.Length);return copy;}
  var result=new byte[frames*channels*2];
  for(int j=0;j<frames;j++)for(int c=0;c<channels;c++){
   int o=j*k*n, a=Sample(b,o+c*k,bits,f);
   if(n>2){a+=(int)(.7*Sample(b,o+2*k,bits,f)); for(int ex=4+c;ex<n;ex+=2)a+=Sample(b,o+ex*k,bits,f)/3;}
   a=Math.Max(-32768,Math.Min(32767,a));int at=(j*channels+c)*2;result[at]=(byte)a;result[at+1]=(byte)(a>>8);
  }return result;
 }
 static void Serve(Relay r,Action<string> status){
  try{
   while(!r.Stopping){
    var client=r.Server.AcceptTcpClient();
    lock(r.Sync){if(r.Stopping){client.Close();break;}r.Client=client;}
    try{
     if(!r.Local.SameSubnet(((IPEndPoint)client.Client.RemoteEndPoint).Address))continue;
     client.NoDelay=true;client.ReceiveTimeout=2000;client.SendTimeout=1200;client.SendBufferSize=8192;
     using(var stream=client.GetStream()){
      if(!Authenticate(stream,r.Code))continue;
      status("Streaming to "+((IPEndPoint)client.Client.RemoteEndPoint).Address);
      StreamAudio(r,client,stream);
     }
    }catch(Exception ex){if(!r.Stopping && !(ex is System.IO.IOException) && !(ex is SocketException))status("Audio stopped: "+ex.Message);}
    finally{client.Close();lock(r.Sync)r.Client=null;}
    if(!r.Stopping)status("Waiting for your phone…");
   }
  }catch(Exception ex){if(!r.Stopping)status("Listener stopped: "+ex.Message);}
  finally{if(r.Capture!=null)r.Capture.Dispose();r.Stop();}
 }
 static bool Authenticate(NetworkStream s,string code){
  int mismatch=0;
  var until=DateTime.UtcNow.AddSeconds(2);
  for(int i=0;i<code.Length;i++){if(DateTime.UtcNow>until)return false;int got=s.ReadByte();if(got<0)return false;mismatch|=got^code[i];}
  return s.ReadByte()==10 && mismatch==0;
 }
 static void StreamAudio(Relay r,TcpClient client,NetworkStream stream){
  int samples=r.Rate/50; byte[] blank=new byte[samples*r.Channels*2];
  var header=Encoding.ASCII.GetBytes(String.Format(CultureInfo.InvariantCulture,"PAR1 {0} {1}\n",r.Rate,r.Channels));
  byte[] data;while(r.Queue.TryTake(out data)){}
  bool capturing=false; var ended=new ManualResetEventSlim(false);
  EventHandler<StoppedEventArgs> onStopped=(s,e)=>ended.Set();
  try{
   if(r.Capture!=null){r.Capture.RecordingStopped+=onStopped; r.Capture.StartRecording();capturing=true;}
   stream.Write(header,0,header.Length);
   double phase=0; var sinceAudio=System.Diagnostics.Stopwatch.StartNew();
   while(!r.Stopping && !ended.IsSet){
    if(client.Client.Poll(0,SelectMode.SelectRead))break;
    if(r.Tone){
     for(int i=0;i<samples;i++){short value=(short)(Math.Sin(phase)*2200);phase=(phase+2*Math.PI*440/r.Rate)%(2*Math.PI);for(int c=0;c<r.Channels;c++){int at=(i*r.Channels+c)*2;blank[at]=(byte)value;blank[at+1]=(byte)(value>>8);}}
     stream.Write(blank,0,blank.Length);Thread.Sleep(20);
    }else if(r.Queue.TryTake(out data,20)){stream.Write(data,0,data.Length);sinceAudio.Restart();}
    else if(sinceAudio.ElapsedMilliseconds>=160)stream.Write(blank,0,blank.Length);
   }
  }finally{
   if(capturing){try{r.Capture.StopRecording();ended.Wait(1000);}catch{}}
   if(r.Capture!=null)r.Capture.RecordingStopped-=onStopped;
  }
 }
 static void SelfTest(string path){
  var log=new List<string>();
  foreach(bool testTone in new[]{true,false}){
   var r=new Relay{Tone=testTone,Code="ABCD12ABCDEF",Local=new Address{IP=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")}};
   try{
    InitAudio(r);r.Server=new TcpListener(IPAddress.Loopback,0);r.Server.Start();
    var server=new Thread(()=>Serve(r,s=>{})){IsBackground=true};server.Start();
    int port=((IPEndPoint)r.Server.LocalEndpoint).Port;
    using(var bad=new TcpClient("127.0.0.1",port)){bad.ReceiveTimeout=2500;var bs=bad.GetStream();var invalid=Encoding.ASCII.GetBytes("999999999999\n");bs.Write(invalid,0,invalid.Length);if(bs.ReadByte()!=-1)throw new Exception("Bad key accepted");}
    using(var client=new TcpClient("127.0.0.1",port)){
     client.ReceiveTimeout=4000;var stream=client.GetStream();var request=Encoding.ASCII.GetBytes(r.Code+"\n");stream.Write(request,0,request.Length);
     var b=new StringBuilder();int next;while((next=stream.ReadByte())!=10 && next>=0 && b.Length<50)b.Append((char)next);
     if(next!=10 || !b.ToString().StartsWith("PAR1 "))throw new Exception("Invalid header");
     using(var player=testTone?null:new System.Media.SoundPlayer(new System.IO.MemoryStream(TestWav()))){
      if(player!=null)player.PlayLooping();
      var pcm=new byte[4096]; bool signal=false;
      for(int i=0;i<40 && !signal;i++){int read=stream.Read(pcm,0,pcm.Length);if(read==0)break;signal=pcm.Take(read).Any(x=>x!=0);}
      if(player!=null)player.Stop();
      if(!signal)throw new Exception("No nonzero PCM received");
      log.Add((testTone?"Tone":"WASAPI loopback")+" PASS: "+b+" and nonzero PCM; wrong key rejected");
     }
    }
    r.Stop();server.Join(3000);
   }catch(Exception e){if(r.Server!=null)r.Stop();log.Add((testTone?"Tone":"WASAPI loopback")+" FAIL: "+e.GetType().Name+" "+e.Message);}
  }
  System.IO.File.WriteAllLines(path,log);
 }
 static byte[] TestWav(){
  using(var s=new System.IO.MemoryStream())using(var w=new System.IO.BinaryWriter(s)){
   const int n=22050; w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(n);w.Write(n*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);
   for(int j=0;j<n;j++)w.Write((short)(1500*Math.Sin(j*2*Math.PI*440/n)));return s.ToArray();
  }
 }
}
sealed class Bootstrap {
 [STAThread] static void Main(string[] args){
  AppDomain.CurrentDomain.AssemblyResolve+=(sender,eventArgs)=>{
   string name=new System.Reflection.AssemblyName(eventArgs.Name).Name;
   if(name!="NAudio" && name!="QRCoder")return null;
   using(var src=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".dll"))
   using(var buffer=new System.IO.MemoryStream()){src.CopyTo(buffer);return System.Reflection.Assembly.Load(buffer.ToArray());}
  };
  Start(args);
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Start(string[] args){AudioRelay.Run(args);}
}


sealed class StudioMark : Control {
 static readonly Image Logo=LoadLogo();
 static Image LoadLogo() {
  using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DUODStudio.png"))
  using(var img=Image.FromStream(stream)) return new Bitmap(img);
 }
 public StudioMark(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  if(Width<=0 || Height<=0)return;
  var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  float scale=Math.Min((float)Width/Logo.Width,(float)Height/Logo.Height);
  float w=Logo.Width*scale,h=Logo.Height*scale;
  g.DrawImage(Logo,(Width-w)/2,(Height-h)/2,w,h);
 }
}
sealed class StudioSplash : Form {
 readonly System.Windows.Forms.Timer fade=new System.Windows.Forms.Timer{Interval=16};
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 public StudioSplash(){
  var ink=Color.FromArgb(21,28,46);
  BackColor=Color.FromArgb(246,247,251);ClientSize=new Size(320,240);FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=false;Opacity=0;
  Controls.Add(new StudioMark{Bounds=new Rectangle(45,54,230,90),ForeColor=ink,AccessibleName="DUOD Studio logo"});
  Controls.Add(new Label{Bounds=new Rectangle(0,157,320,43),Text="DUOD Studio",TextAlign=ContentAlignment.MiddleCenter,ForeColor=ink,Font=new Font("Segoe UI",23,FontStyle.Bold)});
  Shown+=(s,e)=>{clock.Start();fade.Start();};fade.Tick+=(s,e)=>{var t=clock.ElapsedMilliseconds;if(t>=860){fade.Stop();Close();}else Opacity=Math.Max(0,Math.Min(1,Math.Min(t/240d,(860-t)/200d)));};
  KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
 }
 protected override void Dispose(bool disposing){if(disposing)fade.Dispose();base.Dispose(disposing);}
}
