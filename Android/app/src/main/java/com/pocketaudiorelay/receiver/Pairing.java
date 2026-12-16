package com.pocketaudiorelay.receiver;
import java.util.regex.*;
final class Pairing {
 private static final Pattern PATTERN=Pattern.compile("PAR1\\|([0-9]{1,3}(?:\\.[0-9]{1,3}){3})\\|([1-9][0-9]{0,4})\\|([0-9A-F]{12})");
 final String host,code;final int port;
 Pairing(String h,int p,String c){host=h;port=p;code=c;}
 static boolean privateIP(String host){
  if(host==null)return false;
  String[] p=host.split("\\.",-1);if(p.length!=4)return false;
  int[] a=new int[4];for(int i=0;i<4;i++){if(!p[i].matches("0|[1-9][0-9]{0,2}"))return false;a[i]=Integer.parseInt(p[i]);if(a[i]>255)return false;}
  return a[0]==10||a[0]==172&&a[1]>=16&&a[1]<=31||a[0]==192&&a[1]==168;
 }
 static Pairing decode(String payload){
  if(payload==null||payload.length()>40)return null;
  Matcher m=PATTERN.matcher(payload);if(!m.matches()||!privateIP(m.group(1)))return null;
  int p=Integer.parseInt(m.group(2));return p<=65535?new Pairing(m.group(1),p,m.group(3)):null;
 }
}