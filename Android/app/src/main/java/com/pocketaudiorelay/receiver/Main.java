package com.pocketaudiorelay.receiver;

import android.animation.ValueAnimator;
import android.app.Activity;
import android.content.Intent;
import android.content.SharedPreferences;

import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.widget.*;
import java.util.Locale;

public class Main extends Activity {
 private final Handler timer=new Handler(Looper.getMainLooper());
 private TextView status;
 private EditText ip,port,code;
 private Button scan,reconnect;
 private Pairing pending;
 private static Pairing lastPairing;
 private boolean busy(){return Relay.state.startsWith("Connecting")||Relay.state.startsWith("Connected");}
 private int bg,fg,muted,card,accent;
 private final Runnable refresh=new Runnable(){public void run(){status.setText(Relay.state);if(scan!=null)scan.setEnabled(!busy());if(reconnect!=null){reconnect.setVisibility(lastPairing==null?View.GONE:View.VISIBLE);reconnect.setEnabled(!busy());}timer.postDelayed(this,350);}};
 private int dp(int v){return Math.round(v*getResources().getDisplayMetrics().density);}
 private GradientDrawable panel(int color){GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(14));return d;}
 private TextView text(String s,int size){TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(fg);t.setPadding(0,dp(6),0,dp(9));return t;}
 private void muted(LinearLayout l,String t){TextView v=text(t,14);v.setTextColor(muted);l.addView(v);}
 private EditText field(LinearLayout l,String hint,String value,int type){
  EditText e=new EditText(this);e.setHint(hint);e.setSingleLine(true);e.setInputType(type);e.setText(value);e.setTextColor(fg);e.setHintTextColor(muted);e.setPadding(dp(14),dp(10),dp(14),dp(10));e.setBackground(panel(card));e.setMinHeight(dp(52));e.setContentDescription(hint);
  LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.bottomMargin=dp(10);l.addView(e,lp);return e;
 }
 @Override public void onCreate(Bundle b){
  boolean dark=false;
  setTheme(dark?android.R.style.Theme_Material_NoActionBar:android.R.style.Theme_Material_Light_NoActionBar);
  super.onCreate(b);
  bg=Color.parseColor(dark?"#11151C":"#F1F4F8");fg=Color.parseColor(dark?"#F6F8FC":"#151E2B");
  muted=Color.parseColor(dark?"#B0BED1":"#465569"); card=Color.parseColor(dark?"#1E2A39":"#FFFFFF"); accent=Color.parseColor(dark?"#92D7FF":"#004977");
  getWindow().setStatusBarColor(bg);getWindow().setNavigationBarColor(bg);
  getWindow().getDecorView().setSystemUiVisibility(dark?0:View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
  FrameLayout root=new FrameLayout(this);root.setBackgroundColor(bg);root.setFitsSystemWindows(true);
  ScrollView scroll=new ScrollView(this);scroll.setFillViewport(true); root.addView(scroll,new FrameLayout.LayoutParams(-1,-1));
  LinearLayout l=new LinearLayout(this);l.setOrientation(1);l.setPadding(dp(24),dp(24),dp(24),dp(24));scroll.addView(l);setContentView(root);
  ImageView icon=new ImageView(this);icon.setImageResource(R.drawable.pocket_audio_wave);l.addView(icon,new LinearLayout.LayoutParams(dp(56),dp(56)));
  TextView name=text("PocketAudioTraches",28);name.setTypeface(Typeface.DEFAULT,Typeface.BOLD);l.addView(name);
  muted(l,"Stream Windows sound to your phone. Connect both devices to the same Wi-Fi or hotspot, then pair your earbuds in Android settings.");
  SharedPreferences p=getPreferences(0);
  scan=new Button(this);scan.setText("Scan Windows QR");scan.setBackgroundTintList(ColorStateList.valueOf(accent));scan.setTextColor(Color.WHITE);l.addView(scan);
  reconnect=new Button(this);reconnect.setText("Reconnect to last PC");reconnect.setVisibility(lastPairing==null?View.GONE:View.VISIBLE);l.addView(reconnect);
  muted(l,"Or connect manually:");
  ip=field(l,"PC local IP",p.getString("host",""),InputType.TYPE_CLASS_PHONE);
  port=field(l,"Server port",p.getString("port","49825"),InputType.TYPE_CLASS_NUMBER);
  code=field(l,"12-character pairing code","",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
  code.setSaveEnabled(false);
  Button connect=new Button(this);connect.setText("Connect");connect.setBackgroundTintList(ColorStateList.valueOf(accent));connect.setTextColor(dark?Color.BLACK:Color.WHITE);l.addView(connect);
  Button stop=new Button(this);stop.setText("Disconnect");l.addView(stop);
  status=text(Relay.state,17);l.addView(status);muted(l,"Use a trusted local network. Audio is not encrypted.");
  connect.setOnClickListener(v->{String h=ip.getText().toString().trim(),n=port.getText().toString().trim(),c=code.getText().toString().trim().toUpperCase(Locale.ROOT);
   int pn=0;try{pn=Integer.parseInt(n);}catch(NumberFormatException ignored){}
   if(!Pairing.privateIP(h)||pn<1||pn>65535||!c.matches("[0-9A-F]{12}")){Toast.makeText(this,"Enter a private IPv4, valid port and 12 hex characters.",Toast.LENGTH_LONG).show();return;}
   begin(new Pairing(h,pn,c));
  });
  scan.setOnClickListener(v->{if(!busy())startActivityForResult(new Intent(this,Scan.class),41);});
  reconnect.setOnClickListener(v->{if(lastPairing!=null)begin(lastPairing);});
  stop.setOnClickListener(v->stopService(new Intent(this,Relay.class)));
  if(b==null&&ValueAnimator.areAnimatorsEnabled())showIntro(root,scroll,dark);
 }
 private void begin(Pairing info){
  if(busy())return;
  lastPairing=info;String portText=Integer.toString(info.port);
  ip.setText(info.host);port.setText(portText);
  getPreferences(0).edit().putString("host",info.host).putString("port",portText).apply();
  startForegroundService(new Intent(this,Relay.class).putExtra("host",info.host).putExtra("port",info.port).putExtra("code",info.code));
 }
 @Override protected void onActivityResult(int request,int result,Intent data){
  super.onActivityResult(request,result,data);if(request!=41||data==null)return;
  if(data.getBooleanExtra("cameraDenied",false)){Toast.makeText(this,"Camera permission denied. You can connect manually.",Toast.LENGTH_LONG).show();return;}
  if(result==RESULT_OK){pending=Pairing.decode(data.getStringExtra("payload"));if(pending!=null)code.setText("");}
 }
 @Override protected void onPostResume(){super.onPostResume();if(pending!=null){Pairing pair=pending;pending=null;begin(pair);}}
 private void showIntro(FrameLayout root,ScrollView page,boolean dark){
  page.setVisibility(View.INVISIBLE);
  FrameLayout splash=new FrameLayout(this);splash.setBackgroundColor(bg);root.addView(splash,new FrameLayout.LayoutParams(-1,-1));
  ImageView mark=new ImageView(this);mark.setImageResource(R.drawable.duod_studio);mark.setScaleType(ImageView.ScaleType.FIT_CENTER);mark.setAlpha(0f);
  splash.addView(mark,new FrameLayout.LayoutParams(dp(100),dp(100),Gravity.CENTER));
  TextView brand=text("DUOD Studio",34);brand.setGravity(Gravity.CENTER);brand.setTypeface(Typeface.DEFAULT,Typeface.BOLD);brand.setTextColor(dark?Color.WHITE:Color.BLACK);brand.setAlpha(0f);
  splash.addView(brand,new FrameLayout.LayoutParams(-1,-2,Gravity.CENTER));
  mark.animate().alpha(1f).setDuration(215).withEndAction(()->mark.animate().alpha(0f).setStartDelay(240).setDuration(160).withEndAction(()->{
   mark.setVisibility(View.GONE);
   brand.animate().alpha(1f).setDuration(210).withEndAction(()->splash.animate().alpha(0f).setStartDelay(270).setDuration(160).withStartAction(()->page.setVisibility(View.VISIBLE)).withEndAction(()->root.removeView(splash)).start()).start();
  }).start()).start();
 }
 @Override protected void onStart(){super.onStart();timer.post(refresh);}
 @Override protected void onStop(){timer.removeCallbacks(refresh);super.onStop();}
}