using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net.Http;
using System.Web.Script.Serialization;
using System.Reflection;
namespace PointTutor {
class TelemetryTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
 static void Main(){
  foreach(var choice in new[]{"yes|https://example.invalid","no","","yes|https://different.invalid"}){
   var folder=Path.Combine("tests","tmp",Guid.NewGuid().ToString("N"));
   var c=new TelemetryClient(folder,"https://example.invalid");
   c.Transport=(route,body,secret,ct)=>Task.FromResult(true);
   var file=Path.Combine(folder,"install.choice");
   if(choice!="")File.WriteAllText(file,choice);
   c.ApplyInstallChoice();
   bool expected=choice=="yes|https://example.invalid";
   Check(c.Decided&&c.Enabled==expected&&!File.Exists(file)&&c.Count==(expected?2:0),"installer choice "+choice);
   c.End();
   File.WriteAllText(file,expected?"no":"yes|https://example.invalid");
   var upgrade=new TelemetryClient(folder,"https://example.invalid");
   upgrade.Transport=c.Transport;upgrade.ApplyInstallChoice();
   Check(upgrade.Enabled==expected&&upgrade.Id==c.Id,"upgrade preserves preference");
   upgrade.End();
  }
  var path=Path.Combine("tests","tmp",Guid.NewGuid().ToString("N"));
  var t=new TelemetryClient(path,"https://example.invalid");
  int calls=0;string wire="";
  t.Transport=(route,body,secret,ct)=>{calls++;wire=body;return Task.FromResult(false);};
  t.Record("app_start");t.Send().Wait();Check(calls==0&&!t.Enabled&&t.Count==0,"opt in only");
  var id=t.Id;Check(Guid.Parse(id).ToString()==id&&id[14]=='4',"UUID v4");
  t.SetConsent(true);t.Record("feature_used","voice");t.Beat();t.Record("feature_used","C:/secret");t.Record("chat","secret");
  t.Send().Wait();Check(t.Count==4&&wire.Contains("app_heartbeat")&&wire.Contains("github")&&!wire.Contains("secret"),"whitelist + offline queue");
  t.Send().Wait();Check(calls==1,"backoff");
  typeof(TelemetryClient).GetField("previous",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(t,"1.2.2");
  t.End();Thread.Sleep(200);
  var next=new TelemetryClient(path,"https://example.invalid");Check(next.Id==id&&next.Count==5,"restart persistence");
  next.Transport=(r,b,s,c)=>{wire=b;return Task.FromResult(true);};next.Start();next.Send().Wait();
  Check(wire.Contains("app_update")&&next.Id==id,"upgrade retains installation UUID");Check(next.Count==0&&wire.Contains("app_exit"),"offline replay");
  var watch=Stopwatch.StartNew();
  for(int i=0;i<1000;i++)next.Record("teaching_completed",null,222);
  Check(next.Count==384&&watch.ElapsedMilliseconds<1000,"bounded queue 1000 events ms "+watch.ElapsedMilliseconds);
  next.SetConsent(false);next.Record("app_start");Check(next.Count==0&&!next.Enabled,"withdraw and wipe");
  next.Delete().Wait();Check(next.Id!=id,"delete and rotate");
  var foreign=new TelemetryClient(path,"https://new.invalid");Check(!foreign.Decided&&!foreign.Enabled,"new endpoint requires opt in");
  var insecure=new TelemetryClient(path,"http://example.invalid");Check(!insecure.Configured,"HTTP rejected");
  var fail=new TelemetryClient(path,"https://example.invalid");fail.SetConsent(true);
  fail.Transport=(r,b,s,c)=>{throw new HttpRequestException();};fail.Send().Wait();Check(fail.Count>0,"network error isolated");
  fail.SetConsent(false);fail.SetConsent(true);fail.Transport=async(r,b,s,c)=>{await Task.Delay(5000,c);return true;};
  var pending=fail.Send();fail.SetConsent(false);Check(pending.Wait(500)&&fail.Count==0,"pending upload cancelled");
 }
}
}
