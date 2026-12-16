package com.pocketaudiorelay.receiver;
import android.app.*; import android.content.*; import android.os.*; import android.media.*;
import java.net.*;import java.io.*;import java.nio.charset.StandardCharsets;
public class Relay extends Service {
 static volatile String state="Disconnected"; private volatile Socket socket; private int generation;
 static boolean privateIP(String host){
 String[] p=host.split("\\.",-1); if(p.length!=4)return false;
 int[] a=new int[4]; for(int i=0;i<4;i++){if(!p[i].matches("0|[1-9][0-9]{0,2}"))return false;a[i]=Integer.parseInt(p[i]);if(a[i]>255)return false;}
 return a[0]==10||a[0]==172&&a[1]>=16&&a[1]<=31||a[0]==192&&a[1]==168;
 }
 public IBinder onBind(Intent i){return null;}
 public int onStartCommand(Intent i,int flags,int id){
 if(i==null||"stop".equals(i.getAction())){stopSelf();return START_NOT_STICKY;}
 String h=i.getStringExtra("host"), c=i.getStringExtra("code");int port=i.getIntExtra("port",49825);
 if(h==null||!Pairing.privateIP(h)||c==null||!c.matches("[0-9A-F]{12}")||port<1||port>65535){stopSelf();return START_NOT_STICKY;}
 if(socket!=null) return START_NOT_STICKY;
 NotificationManager manager=getSystemService(NotificationManager.class);manager.createNotificationChannel(new NotificationChannel("relay","PC audio",NotificationManager.IMPORTANCE_LOW));
 PendingIntent open=PendingIntent.getActivity(this,1,new Intent(this,Main.class),PendingIntent.FLAG_IMMUTABLE);
 PendingIntent disconnect=PendingIntent.getService(this,2,new Intent(this,Relay.class).setAction("stop"),PendingIntent.FLAG_IMMUTABLE);
 startForeground(10,new Notification.Builder(this,"relay").setSmallIcon(android.R.drawable.ic_media_play).setContentTitle("PocketAudioTraches").setContentText("PC audio connection is active").setContentIntent(open).setOngoing(true).addAction(android.R.drawable.ic_media_pause,"Disconnect",disconnect).build());
 final Socket s=new Socket();socket=s;int gen=++generation;state="Connecting…"; new Thread(()->play(s,h,port,c,gen,id),"PC-audio").start();return START_NOT_STICKY;
 }
 static String line(InputStream in)throws IOException{ByteArrayOutputStream b=new ByteArrayOutputStream();for(int j=0;j<64;j++){int n=in.read();if(n==-1)throw new EOFException();if(n==10)return b.toString("US-ASCII");if(n<32||n>126)throw new IOException("Unexpected server response");b.write(n);}throw new IOException("Unexpected server response");}
 void play(Socket s,String h,int p,String c,int gen,int id){AudioTrack track=null;
 AudioManager am=getSystemService(AudioManager.class);AudioFocusRequest focus=null;String result="Disconnected";
 try(Socket ignored=s){
 s.connect(new InetSocketAddress(h,p),4000);s.setSoTimeout(6500);s.setTcpNoDelay(true);s.getOutputStream().write((c+"\n").getBytes(StandardCharsets.US_ASCII));
 InputStream in=new BufferedInputStream(s.getInputStream(),4096);String hello;
 try{hello=line(in);}catch(EOFException e){throw new IOException("Pairing refused. Check the code and try again.");}
 if(hello.equals("ERR"))throw new IOException("Pairing refused. Check the code and try again.");
 if(!hello.matches("PAR1 [0-9]{4,6} [12]"))throw new IOException("Not a compatible relay server");
 String[] parts=hello.split(" ");int rate=Integer.parseInt(parts[1]),channels=Integer.parseInt(parts[2]);if(rate<8000||rate>192000)throw new IOException("Unsupported audio format");
 int mask=channels==2?AudioFormat.CHANNEL_OUT_STEREO:AudioFormat.CHANNEL_OUT_MONO;int min=AudioTrack.getMinBufferSize(rate,mask,AudioFormat.ENCODING_PCM_16BIT);if(min<=0)throw new IOException("Phone cannot play this sample rate");
 AudioAttributes a=new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build();
 focus=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN).setAudioAttributes(a).setOnAudioFocusChangeListener(f->{if(f==AudioManager.AUDIOFOCUS_LOSS||f==AudioManager.AUDIOFOCUS_LOSS_TRANSIENT) new Handler(Looper.getMainLooper()).post(()->{if(socket==s){state="Audio interrupted";stopSelf();}});}).build();
 if(am.requestAudioFocus(focus)!=AudioManager.AUDIOFOCUS_REQUEST_GRANTED)throw new IOException("Phone audio is in use");
 track=new AudioTrack.Builder().setAudioAttributes(a).setAudioFormat(new AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT).setSampleRate(rate).setChannelMask(mask).build()).setBufferSizeInBytes(Math.max(min,(rate/20)*channels*2)).setTransferMode(AudioTrack.MODE_STREAM).build();
 s.setSoTimeout(0);track.play(); if(socket==s)state="Connected • PC audio";
 byte[] buf=new byte[4096];int align=channels*2, residue=0;
 while(!s.isClosed()){int n=in.read(buf,residue,buf.length-residue);if(n<0)break;int total=n+residue, size=total-total%align;
 for(int written=0;written<size;){int w=track.write(buf,written,size-written,AudioTrack.WRITE_BLOCKING);if(w<=0)throw new IOException("Playback stopped");written+=w;}
 residue=total-size;if(residue!=0)System.arraycopy(buf,size,buf,0,residue);}
 }catch(SocketTimeoutException e){result="Timed out. Check Wi-Fi, firewall and server.";}catch(IOException|RuntimeException e){result="Disconnected: "+(e.getMessage()==null?"audio connection failed":e.getMessage());}
 finally{if(track!=null){try{track.release();}catch(RuntimeException ignored){}}if(focus!=null)am.abandonAudioFocusRequest(focus);
 final String message=result;new Handler(Looper.getMainLooper()).post(()->{if(gen==generation&&socket==s){socket=null;state=message;stopSelf();}});}
 }
 public void onDestroy(){generation++;Socket s=socket;socket=null;if(s!=null){try{s.close();}catch(IOException ignored){}if(!state.equals("Audio interrupted"))state="Disconnected";}stopForeground(STOP_FOREGROUND_REMOVE);super.onDestroy();}
}