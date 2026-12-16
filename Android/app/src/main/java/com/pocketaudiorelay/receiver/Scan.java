package com.pocketaudiorelay.receiver;
import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.hardware.Camera;
import android.os.*;
import android.view.*;
import android.widget.*;
import com.google.zxing.*;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;
import java.io.IOException;
import java.util.List;
import java.util.concurrent.*;

@SuppressWarnings("deprecation")
public class Scan extends Activity implements SurfaceHolder.Callback {
 private Camera camera;private SurfaceHolder surface;private TextView caption;
 private ExecutorService worker; private boolean active,done; private int generation;
 private final Handler ui=new Handler(Looper.getMainLooper());
 @Override public void onCreate(Bundle state){
  super.onCreate(state);worker=Executors.newSingleThreadExecutor();
  LinearLayout root=new LinearLayout(this);root.setOrientation(1);root.setBackgroundColor(Color.WHITE);
  root.setFitsSystemWindows(true);setContentView(root);
  caption=new TextView(this);caption.setTextColor(Color.BLACK);caption.setTextSize(16);caption.setPadding(24,16,24,16);caption.setText("Point the camera at the QR code on the Windows app.");root.addView(caption,new LinearLayout.LayoutParams(-1,-2));
  SurfaceView preview=new SurfaceView(this);root.addView(preview,new LinearLayout.LayoutParams(-1,0,1));preview.getHolder().addCallback(this);
  Button cancel=new Button(this);cancel.setText("Cancel · enter IP manually");cancel.setOnClickListener(v->finish());root.addView(cancel);
  if(checkSelfPermission(Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED&&state==null)requestPermissions(new String[]{Manifest.permission.CAMERA},1);
 }
 @Override protected void onResume(){super.onResume();active=true;startCamera();}
 @Override protected void onPause(){active=false;closeCamera();super.onPause();}
 @Override protected void onDestroy(){if(worker!=null)worker.shutdownNow();super.onDestroy();}
 @Override public void onRequestPermissionsResult(int code,String[] perms,int[] results){
  super.onRequestPermissionsResult(code,perms,results);
  if(results.length>0&&results[0]==PackageManager.PERMISSION_GRANTED)startCamera();
  else{setResult(RESULT_CANCELED,new Intent().putExtra("cameraDenied",true));finish();}
 }
 @Override public void surfaceCreated(SurfaceHolder holder){surface=holder;startCamera();}
 @Override public void surfaceChanged(SurfaceHolder holder,int format,int w,int h){}
 @Override public void surfaceDestroyed(SurfaceHolder holder){surface=null;closeCamera();}
 private void closeCamera(){
  generation++;Camera c=camera;camera=null;
  if(c!=null){try{c.setOneShotPreviewCallback(null);c.stopPreview();}catch(RuntimeException ignored){}finally{c.release();}}
 }
 private void startCamera(){
  if(!active||done||surface==null||camera!=null||checkSelfPermission(Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED)return;
  try{
   int selected=-1;Camera.CameraInfo info=new Camera.CameraInfo();
   for(int j=0;j<Camera.getNumberOfCameras();j++){Camera.getCameraInfo(j,info);if(info.facing==Camera.CameraInfo.CAMERA_FACING_BACK){selected=j;break;}}
   if(selected<0)throw new IOException("Rear camera not available");
   camera=Camera.open(selected);Camera.Parameters p=camera.getParameters();
   Camera.Size best=p.getPreviewSize();
   for(Camera.Size s:p.getSupportedPreviewSizes()){
    if(Math.abs((long)s.width*s.height-921600)<Math.abs((long)best.width*best.height-921600))best=s;
   }
   p.setPreviewSize(best.width,best.height);p.setPreviewFormat(android.graphics.ImageFormat.NV21);
   List<String> focus=p.getSupportedFocusModes();if(focus!=null&&focus.contains(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE))p.setFocusMode(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE);
   camera.setParameters(p);
   int rotation=getWindowManager().getDefaultDisplay().getRotation();
   int degrees=rotation==Surface.ROTATION_90?90:rotation==Surface.ROTATION_180?180:rotation==Surface.ROTATION_270?270:0;
   camera.setDisplayOrientation((info.orientation-degrees+360)%360);
   camera.setPreviewDisplay(surface);camera.startPreview();nextFrame(camera,best.width,best.height,generation);
  }catch(IOException|RuntimeException e){closeCamera();caption.setText("Camera unavailable. Cancel and enter the IP and pairing code manually.");}
 }
 private void nextFrame(Camera c,int w,int h,int gen){
  if(!active||done||c!=camera||gen!=generation)return;
  c.setOneShotPreviewCallback((bytes,source)->{
   if(bytes==null||bytes.length<(long)w*h){ui.postDelayed(()->nextFrame(c,w,h,gen),100);return;}
   byte[] data=bytes.clone();
   worker.execute(()->{
    String result=null;
    try{
     PlanarYUVLuminanceSource lum=new PlanarYUVLuminanceSource(data,w,h,0,0,w,h,false);
     result=new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(lum))).getText();
    }catch(ReaderException|RuntimeException ignored){}
    final String payload=result;final Pairing pairing=Pairing.decode(result);
    ui.post(()->{
     if(!active||done||c!=camera||gen!=generation)return;
     if(pairing!=null){done=true;setResult(RESULT_OK,new Intent().putExtra("payload",payload));finish();return;}
     if(payload!=null)caption.setText("Not a valid PocketAudioTraches QR. Scan the code in the Windows app.");
     ui.postDelayed(()->nextFrame(c,w,h,gen),90);
    });
   });
  });
 }
}