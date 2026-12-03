using System;using System.IO;using System.Linq;using System.Collections;using System.Collections.Generic;using UnityEngine;using UnityEngine.AI;
namespace ServiceGameV2 {
 // V19 regression: monsters-only story, hands and torch, taped door notes, knock/talk flow, walking every house on foot
 // from the door to its delivery table through the furnished rooms, the Harrow watcher rules, depot reporting, and the
 // last night's unsurveyed parcel. Run: Service.exe -serviceSmoke -serviceV19 with SERVICE_CAPTURE_DIR set.
 public sealed class ServiceV19Smoke:MonoBehaviour {
  ServiceDirector d;string dir;readonly List<string> checks=new List<string>();
  public void Run(ServiceDirector director){d=director;dir=Environment.GetEnvironmentVariable("SERVICE_CAPTURE_DIR");Directory.CreateDirectory(dir);StartCoroutine(Guard());}
  IEnumerator Guard(){var stack=new Stack<IEnumerator>();stack.Push(Check());bool failed=false;
   while(stack.Count>0){object next=null;bool more=false;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){Debug.LogException(e);checks.Add("FAIL "+e.Message);failed=true;break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested)stack.Push(nested);else yield return next;}
   File.WriteAllLines(Path.Combine(dir,"results.txt"),new[]{failed||checks.Any(c=>c.StartsWith("FAIL"))?"FAIL":"PASS"}.Concat(checks));Application.Quit(failed?1:0);}
  static Color[] Grab(RenderTexture rt,Rect r){var prev=RenderTexture.active;RenderTexture.active=rt;var t=new Texture2D(Mathf.Max(1,(int)r.width),Mathf.Max(1,(int)r.height),TextureFormat.RGB24,false);t.ReadPixels(r,0,0);t.Apply();RenderTexture.active=prev;var px=t.GetPixels();Destroy(t);return px;}
  IEnumerator Hushed(float max){float end=Time.time+max;while(Time.time<end&&d.Scenes&&!d.Scenes.PagerShown)yield return null;float q=0;while(q<1.2f&&Time.time<end){q=string.IsNullOrEmpty(d.Notice)?q+Time.deltaTime:0;yield return null;}}
  void Require(bool ok,string message){if(!ok)throw new Exception(message);checks.Add("PASS "+message);File.WriteAllLines(Path.Combine(dir,"progress.txt"),checks);}
  void Soft(bool ok,string message){checks.Add((ok?"PASS ":"FAIL ")+message);File.WriteAllLines(Path.Combine(dir,"progress.txt"),checks);}
  IEnumerator Face(Vector3 target){var delta=target-d.Scene.View.transform.position;d.Player.SmokeLook(Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,-Mathf.Atan2(delta.y,new Vector2(delta.x,delta.z).magnitude)*Mathf.Rad2Deg);yield return new WaitForSeconds(.25f);}
  IEnumerator Shot(string name){yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(dir,name+".png"));yield return new WaitForSeconds(.2f);}
  static Vector3 Outward(ServiceProperty p){var o=p.Door.position-p.InteriorBounds.center;o.y=0;return o.sqrMagnitude<.01f?p.Door.forward:o.normalized;}
  // Walk the player's own capsule along the navmesh path: furniture that blocks the way shows up as a physical obstruction.
  IEnumerator Walk(Vector3 target,string label){
   Require(NavMesh.SamplePosition(d.Scene.Walker.transform.position,out var from,2,NavMesh.AllAreas),"Navigation start "+label);
   Require(NavMesh.SamplePosition(target,out var to,2,NavMesh.AllAreas),"Navigation goal "+label);
   var path=new NavMeshPath();Require(NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete,"Connected route "+label);
   foreach(var corner in path.corners){float timeout=Time.time+25;
    while(Vector2.Distance(new Vector2(d.Scene.Walker.transform.position.x,d.Scene.Walker.transform.position.z),new Vector2(corner.x,corner.z))>.22f){
     if(Time.time>timeout){d.Player.SmokeWalk=Vector2.zero;yield return Shot("obstructed-"+label.Replace(' ','-'));throw new Exception("Physical obstruction on "+label+" at "+d.Scene.Walker.transform.position+" toward "+corner);}
     d.Player.SmokeFace(corner);d.Player.SmokeWalk=Vector2.up;yield return null;}
    d.Player.SmokeWalk=Vector2.zero;}
   yield return new WaitForSeconds(.2f);
  }
  IEnumerator Check(){
   yield return new WaitForSeconds(1);d.BeginShift(0);d.PaperOpen=false;yield return new WaitForSeconds(.2f);
   if(Environment.GetCommandLineArgs().Contains("-smokeV22Only")){yield return V22();yield break;} // iteration aid
   if(Environment.GetCommandLineArgs().Contains("-smokeV23Only")){yield return V23();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV25Only")){yield return V25();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV26Only")){yield return V26();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV27Only")){yield return V27();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV28Only")){yield return V28();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV29Only")){yield return V29();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-smokeV30RoadOnly")){yield return V30Road();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-titleProbe")){yield return TitleProbe();yield break;}
   if(Environment.GetCommandLineArgs().Contains("-propDiff")){yield return PropDiff28();yield break;}
   // Story and cast: monsters only.
   Require(d.Scene.GetComponentsInChildren<Transform>(true).All(t=>!t.name.Contains("stalker")&&!t.name.Contains("Depot worker")),"No human stalker or depot worker in the county");
   Require(ServiceScript.For(1)!=null&&ServiceScript.Note(3,0).Contains("lamp"),"Script text loaded (notes)");
   // Hands, torch and flashlight.
   var hands=d.Scene.View.GetComponentInChildren<ServiceHands>();Require(hands!=null&&hands.Rig!=null&&hands.Torch!=null,"First-person hands with torch installed");
   Require(d.Scene.Flashlight&&d.Scene.Flashlight.transform.IsChildOf(hands.Torch),"Flashlight rides on the torch lens");
   d.Player.SmokePlaceWalker(d.Scene.Car.position-d.Scene.Car.right*2.4f);yield return new WaitForSeconds(5.2f);Require(hands.Visible,"Hands visible on foot");yield return Shot("hands-on-foot");
   Require(d.Camcorder!=null&&d.Camcorder.Level>=1,"Camcorder filter active by default (level "+(d.Camcorder?d.Camcorder.Level:-1)+")");
   // Every house: note, knock, talk or let yourself in, walk to the table on foot, deliver.
   foreach(int index in new[]{0,1,3,4,5}){
    d.BeginShift(index==4?1:0);d.PaperOpen=false;var p=d.Property(index);var o=Outward(p);
    d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);
    Require(p.DoorPanel&&p.KnockPoint,"Working door at property "+index);
    if(p.NoticePoint&&!string.IsNullOrEmpty(p.NoticeText)){yield return Face(p.NoticePoint.position);Require(d.NearbyNotice()==index,"Taped note readable at "+index);yield return null;Require(d.HUD.NoteMarked==index,"The note being aimed at is marked on screen at "+index);
     if(d.Scene.Flashlight){bool was=d.Scene.Flashlight.enabled;d.Scene.Flashlight.enabled=true;yield return Shot(index+"-note-prompt-torch");d.Scene.Flashlight.enabled=was;}
     d.ReadNotice(index);yield return null;Require(d.NoteOpen==index,"Note held up to read at "+index);yield return null;
     var firstWord=p.NoticeText.Split(new[]{' ','\n'},StringSplitOptions.RemoveEmptyEntries)[0];Require(d.HUD.NoteTranscript.Length>10&&d.HUD.NoteTranscript.Contains(firstWord),"Typed transcript under the note at "+index);
     yield return Shot(index+"-note");d.CloseNote();}
    yield return Face(p.KnockPoint.position);Require(d.NearbyKnockDoor()==index,"Can knock at "+index+(p.NoticePoint?" (after reading the note)":""));
    yield return Face(d.Scene.View.transform.position+o*4);Require(d.NearbyKnockDoor()!=index,"No knock while facing away "+index);yield return Face(p.KnockPoint.position);
    yield return new WaitForSeconds(.35f);Require(d.Guide.Direction=="KNOCK AT THE DOOR","Route line on the step says to knock at "+index+" ('"+d.Guide.Direction+"')");
    d.Attempt(index,ServiceResult.Served);float until=Time.time+25;while(d.Busy&&Time.time<until)yield return null;yield return new WaitForSeconds(.5f);
    if(d.IsFriendly(index)){Require(d.ResultAt(index)==ServiceResult.Served,"Resident served in person at "+index);yield return Shot(index+"-served");continue;}
    Require(d.AccessGranted(index),"Knock unlatches the door at "+index);yield return Shot(index+"-door-open");
    if(p.NoticePoint&&!string.IsNullOrEmpty(p.NoticeText)){yield return Face(p.NoticePoint.position);Require(d.NearbyNotice()!=index,"No note prompt once the door is open at "+index);}
    d.Player.SmokePlaceWalker(p.Door.position+o*1.0f);yield return new WaitForSeconds(.3f);
    // the scripted walk to the table checks the table, not the woman at Morrow's desk (her own tests run her)
    ServiceBlink.QuietInTests=true;yield return Walk(p.TableApproach.position,"door to table "+index);
    yield return Face(p.DeliveryPoint.position);yield return Shot(index+"-table");
    Soft(d.NearbyDoor()==index,"Delivery table reachable at "+index);ServiceBlink.QuietInTests=false; // at the table she cannot be seen (closer than 3.5 m)
    yield return new WaitForSeconds(.35f);Require(d.Guide.Direction=="LEAVE THE PAPERS ON THE TABLE","Route line indoors says to leave the papers at "+index+" ('"+d.Guide.Direction+"')");
    {var blockers=Physics.OverlapSphere(p.TableApproach.position+Vector3.up*1.0f,.22f,~0,QueryTriggerInteraction.Ignore).Where(c=>!(c is CharacterController)&&!c.transform.IsChildOf(d.Scene.Walker.transform)&&!c.transform.IsChildOf(d.Scene.View.transform)).Select(c=>c.name).ToArray();Require(blockers.Length==0,"Standing spot at the table is clear at "+index+(blockers.Length>0?" (blocked by "+string.Join(", ",blockers)+")":""));}
    if(d.NearbyDoor()==index){int placed=d.PapersPlaced;d.Attempt(index,ServiceResult.LeftAtDoor);
     // V21: the hand sets the papers down before the house answers; the copy ends on its table, in sight
     Require(d.Busy&&d.ResultAt(index)==ServiceResult.Pending&&!p.PostedPaper.activeSelf,"Papers wait for the hand at "+index);
     float placeUntil=Time.time+4;while(d.Busy&&Time.time<placeUntil)yield return null;
     Require(d.ResultAt(index)!=ServiceResult.Pending&&d.PapersPlaced==placed+1,"Papers left at "+index);
     Require(p.PostedPaper.activeSelf&&Vector3.Distance(p.PostedPaper.transform.position,p.DeliveryPoint.position)<.6f&&Mathf.Abs(p.PostedPaper.transform.position.y-p.DeliveryPoint.position.y)<.02f,"Papers came to rest on the table at "+index);
     Require(!ServicePaperPlacement.LastHidden,"Papers on the table are in sight from where they were left at "+index);
     yield return Shot(index+"-papers-down");d.Horror.ResetEncounter();}
   }
   // Harrow Lodge watcher: staring kills, stillness facing away survives, walking kills.
   var watcher=d.Property(3);d.BeginShift(1);d.PaperOpen=false;d.Player.SmokePlaceWalker(watcher.TableApproach.position);yield return null;d.Horror.Begin(3);yield return new WaitForSeconds(.2f);
   yield return Face(d.Horror.Agent.transform.position+Vector3.up*1.15f);yield return new WaitForSeconds(2.5f);Require(d.Horror.Caught,"Staring at the watcher is fatal");yield return new WaitForSeconds(5);
   d.Horror.ResetEncounter();d.Player.SmokePlaceWalker(watcher.TableApproach.position);yield return null;d.Horror.Begin(3);yield return null;var away=d.Scene.View.transform.position-(d.Horror.Agent.transform.position-d.Scene.View.transform.position);yield return Face(away);{float tw=Time.time+9.2f,nx=0;while(Time.time<tw){if(Time.time>nx){nx=Time.time+.3f;d.Horror.SteadyNerve();}yield return null;}}
   Require(!d.Horror.Caught&&!d.Horror.Active,"Standing still facing away, holding your nerve (E), survives the watcher ("+d.Horror.NervePresses+" presses)");
   // V25: ...but stand there doing nothing and your nerve goes - you turn round
   {d.Horror.ResetEncounter();d.Player.SmokePlaceWalker(watcher.TableApproach.position);yield return null;d.Horror.Begin(3);yield return Face(away);int nb=d.Horror.NerveBreaks;float tw=Time.time+9;while(Time.time<tw&&!d.Horror.Caught)yield return null;
    Require(d.Horror.Caught&&d.Horror.NerveBreaks==nb+1,"Not holding your nerve, you turn round and it has you ("+d.Horror.Elapsed.ToString("F1")+" s)");yield return new WaitForSeconds(4f);d.Horror.ResetEncounter();}
   d.Horror.ResetEncounter();d.Player.SmokePlaceWalker(watcher.TableApproach.position);yield return null;d.Horror.Begin(3);yield return Face(away);yield return new WaitForSeconds(1.2f);d.Player.SmokeWalk=Vector2.up;yield return new WaitForSeconds(.4f);d.Player.SmokeWalk=Vector2.zero;Require(d.Horror.Caught,"Walking during the watcher is fatal");d.Horror.ResetEncounter();
   // Depot report.
   d.BeginShift(0);d.PaperOpen=false;foreach(var entry in d.Docket)entry.Result=ServiceResult.Served;d.Player.TeleportCar(new Vector3(-10,.08f,0),Quaternion.identity);d.Player.EnterCar();d.Player.StopEngine();yield return null;Require(d.CanFinish,"Report can be filed at the depot");Require(d.TryFinishShift(),"Report accepted");
   // Last night: the unsurveyed parcel on the closed road.
   d.BeginShift(2);d.PaperOpen=false;yield return new WaitForSeconds(.3f);var parcel=d.Property(2);Require(parcel.gameObject.activeInHierarchy,"Unsurveyed parcel present on the last night");
   var po=Outward(parcel);d.Player.SmokePlaceWalker(parcel.Gate.position);yield return new WaitForSeconds(.3f);yield return Walk(parcel.Door.position+po*1.4f,"parcel drive");
   if(parcel.NoticePoint){yield return Face(parcel.NoticePoint.position);Require(d.NearbyNotice()==2,"Parcel note readable");d.ReadNotice(2);yield return null;yield return Shot("2-note");d.CloseNote();}
   yield return Face(parcel.KnockPoint.position);d.Attempt(2,ServiceResult.Served);float t2=Time.time+15;while(d.Busy&&Time.time<t2)yield return null;yield return new WaitForSeconds(.5f);Require(d.AccessGranted(2),"Parcel door opens");
   ServiceBlink.QuietInTests=true;d.Player.SmokePlaceWalker(parcel.Door.position+po*1.0f);yield return new WaitForSeconds(.3f);yield return Walk(parcel.TableApproach.position,"door to table 2");yield return Face(parcel.DeliveryPoint.position);yield return Shot("2-table");Soft(d.NearbyDoor()==2,"Parcel table reachable");ServiceBlink.QuietInTests=false; // June by the bed has her own test (V29)
   yield return V21();
   yield return V22();
   yield return V23();
   yield return V25();
   yield return V26();
   yield return V27();
   yield return V28();
   yield return V29();
  }
  // ---- V22: the playtest round.
  // V28b: down the drive the way a person runs it (its own points back to the gate), then to the car
  IEnumerator RunDrive(ServiceProperty p,Func<bool> stop){var A=p.ApproachRoute;if(A!=null&&A.Length>3){int k=0;float bd=9e9f;for(int i=0;i<A.Length;i++){float dd=FlatV(A[i]-d.Scene.Walker.transform.position).magnitude;if(dd<bd){bd=dd;k=i;}}
    for(int i=k-2;i>=0&&!stop();i-=3)yield return Sprint(A[i],true,10,stop);}
   if(!stop()){var car=d.Scene.Car;yield return Sprint(car.position-car.right*2.2f,true,20,stop);}}
  IEnumerator Sprint(Vector3 target,bool sprint,float giveUp,Func<bool> stop){
   bool sa=NavMesh.SamplePosition(d.Scene.Walker.transform.position,out var a,2.5f,NavMesh.AllAreas),sb=NavMesh.SamplePosition(target,out var b,2.5f,NavMesh.AllAreas);Require(sa&&sb,"Navmesh under the flight to "+target);
   var path=new NavMeshPath();Require(NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete,"Connected flight to "+target);float end=Time.time+giveUp;
   float traceAt=0;
   foreach(var c in path.corners){while(Vector2.Distance(new Vector2(d.Scene.Walker.transform.position.x,d.Scene.Walker.transform.position.z),new Vector2(c.x,c.z))>.35f){if(Time.time>end||stop()){d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;yield break;}d.Player.SmokeFace(c);d.Player.SmokeSprint=sprint;d.Player.SmokeWalk=Vector2.up;
     if(Time.time>traceAt){traceAt=Time.time+.5f;var ag=d.Horror.Agent;File.AppendAllText(Path.Combine(dir,"trace.txt"),$"{Time.time:F1} walker {d.Scene.Walker.transform.position} v {d.Player.HorizontalSpeed:F1} stam {d.Player.Stamina:F2} sprint {d.Player.Sprinting} | creature {(ag?ag.transform.position.ToString():"-")} gap {(ag?Vector3.Distance(ag.transform.position,d.Scene.Walker.transform.position):-1):F1} speed {(ag?ag.velocity.magnitude:0):F1} phase {d.Horror.Phase} | torch {(d.Scene.Flashlight?(d.Scene.Flashlight.enabled?"on":"OFF")+" i "+d.Scene.Flashlight.intensity.ToString("F1")+" aim "+Vector3.Angle(d.Scene.Flashlight.transform.forward,d.Scene.View.transform.forward).ToString("F0")+" pitch "+(Mathf.Asin(Mathf.Clamp(d.Scene.Flashlight.transform.forward.y,-1f,1f))*Mathf.Rad2Deg).ToString("F0"):"-")} near {(d.TorchExposure?d.TorchExposure.LastDistance:-1):F1} view pitch {(Mathf.Asin(Mathf.Clamp(d.Scene.View.transform.forward.y,-1f,1f))*Mathf.Rad2Deg):F0}"+System.Environment.NewLine);}
     yield return null;}}
   d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;}
  static Vector3 FlatV(Vector3 v)=>new Vector3(v.x,0,v.z);
  // what the dog stands on, judged from the colliders (not the mover's own rules): the ground, or part of a building
  // V23: Rex has a body now - skip it (and anything else of the dog) when asking what he stands on
  bool OnBuilding(Vector3 at){var dog=d&&d.Life?d.Life.DogTransform:null;RaycastHit hit=default;bool any=false;foreach(var h in Physics.RaycastAll(at+Vector3.up*1f,Vector3.down,3f,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore)){if(dog&&h.collider.transform.IsChildOf(dog))continue;if(!any||h.distance<hit.distance){hit=h;any=true;}}
   if(!any||hit.collider is TerrainCollider)return false;var s=hit.collider.GetComponentInParent<ServiceSurface>();return s==null||s.Kind=="wood";}
  // ---- V23 (the playtest round after V22)
  // ---------------------------------------------------------------- V25
  static Vector3 Along25(Vector3[] c,float need){for(int i=1;i<c.Length;i++){float len=Vector3.Distance(c[i-1],c[i]);if(len>=need)return Vector3.Lerp(c[i-1],c[i],need/Mathf.Max(len,1e-4f));need-=len;}return c[c.Length-1];}
  IEnumerator Watch25(Vector3 at,float seconds,Func<bool> until){float t=Time.time+seconds;while(Time.time<t&&!until()){var dl=at-d.Scene.View.transform.position;d.Player.SmokeLook(Mathf.Atan2(dl.x,dl.z)*Mathf.Rad2Deg,-Mathf.Atan2(dl.y,new Vector2(dl.x,dl.z).magnitude)*Mathf.Rad2Deg);yield return null;}}
  IEnumerator V25(){
   // -- Bell's night-two ambush, leaving straight across the lawn (a playtester did, and nothing came)
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int am=d.Horror.ReturnAmbushes;
    var ko=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+ko*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(4,ServiceResult.Served);{float tk=Time.time+15;while(d.Busy&&Time.time<tk)yield return null;} // knock first: the latch gives
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(4,ServiceResult.LeftAtDoor);float t=Time.time+12;while(d.Busy&&Time.time<t)yield return null;
    var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*2.6f);yield return new WaitForSeconds(2.2f);
    var R=p.ApproachRoute;var down=FlatV(R[0]-R[R.Length-1]).normalized;var lawn=Vector3.Cross(Vector3.up,down);
    var target=p.Door.position+o*3f+lawn*28f;if(Physics.Raycast(p.Door.position+o*3f+Vector3.up*1.2f,lawn,12f,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore))target=p.Door.position+o*3f-lawn*28f;
    t=Time.time+16;while(Time.time<t&&d.Horror.ReturnAmbushes==am){d.Player.SmokeFace(target+Vector3.up*1.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    DriveProgress25(p,d.Scene.Walker.transform.position,out float lat);
    Require(d.Horror.ReturnAmbushes==am+1&&d.Horror.BacklightOn,"Bell's night-two ambush comes when you leave across the lawn too, the hall light behind him on ("+lat.ToString("F1")+" m off the drive; "+d.Horror.ReturnState+")");d.Horror.ResetEncounter();}
   // -- the blink: night one, on Morrow's landing, someone is standing at the desk
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(5);int shows=d.Blink.Shows;var desk=p.TableApproach.position;Vector3 spot=desk;bool ok=false;
    var path=new UnityEngine.AI.NavMeshPath();
    if(UnityEngine.AI.NavMesh.SamplePosition(desk,out var a,1f,UnityEngine.AI.NavMesh.AllAreas)&&UnityEngine.AI.NavMesh.SamplePosition(p.Door.position-Outward(p)*1.5f,out var b,2f,UnityEngine.AI.NavMesh.AllAreas)&&UnityEngine.AI.NavMesh.CalculatePath(a.position,b.position,UnityEngine.AI.NavMesh.AllAreas,path))
     for(float back=8f;back>=4.5f&&!ok;back-=.5f){var at=Along25(path.corners,back);if(Mathf.Abs(at.y-desk.y)>.6f)continue;if(ServiceInteraction.Clear(at+Vector3.up*1.6f,desk+Vector3.up*1.5f,null,d.Scene.Walker.transform)){spot=at;ok=true;}}
    Require(ok,"A place on Morrow's landing with the desk in sight");
    d.Player.SmokePlaceWalker(spot);yield return new WaitForSeconds(.3f);yield return Watch25(desk+Vector3.up*1.3f,6f,()=>d.Blink.Shows>shows);
    Require(d.Blink.Shows==shows+1&&d.Blink.LastSpot==0,"Night one on Morrow's landing: your character blinks, and someone is standing at the desk");
    float t=Time.time+1.5f;while(Time.time<t&&!d.Blink.FigureShown)yield return null;Require(d.Blink.FigureShown,"...she is there between the blinks");yield return new WaitForSeconds(.55f);yield return Shot("v25-blink-morrow");
    t=Time.time+7;while(Time.time<t&&d.Blink.FigureShown)yield return null;Require(!d.Blink.FigureShown&&d.Blink.Blinks>=2,"...and after the next blink she is gone ("+d.Blink.Blinks+" blinks)");}
   // -- the blink: night two at Bell's, papers down, someone in the hall between you and the front door
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);var ko=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+ko*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(4,ServiceResult.Served);{float tk=Time.time+15;while(d.Busy&&Time.time<tk)yield return null;} // knock first: the latch gives
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);
    d.Attempt(4,ServiceResult.LeftAtDoor);float t=Time.time+12;while(d.Busy&&Time.time<t)yield return null;d.Horror.ResetEncounter();int shows=d.Blink.Shows;
    bool spotOk=ServiceBlink.HallSpot(p,d.Scene.Walker.transform.position,out var hall);Vector3 view=d.Scene.Walker.transform.position;bool ok=false;
    if(spotOk){var path=new UnityEngine.AI.NavMeshPath();if(UnityEngine.AI.NavMesh.SamplePosition(hall,out var a,1f,UnityEngine.AI.NavMesh.AllAreas)&&UnityEngine.AI.NavMesh.SamplePosition(view,out var b,1.5f,UnityEngine.AI.NavMesh.AllAreas)&&UnityEngine.AI.NavMesh.CalculatePath(a.position,b.position,UnityEngine.AI.NavMesh.AllAreas,path))
      for(float back=7f;back>=3.6f&&!ok;back-=.4f){var at=Along25(path.corners,back);if(ServiceInteraction.Clear(at+Vector3.up*1.6f,hall+Vector3.up*1.5f,null,d.Scene.Walker.transform)&&ServiceLife.Indoors(p,at)){view=at;ok=true;}}}
    Require(spotOk&&ok,"Bell's hall: the spot between you and the door, and a place in the house that sees it");
    d.Player.SmokePlaceWalker(view);yield return new WaitForSeconds(.3f);yield return Watch25(hall+Vector3.up*1.3f,6f,()=>d.Blink.Shows>shows);
    Require(d.Blink.Shows==shows+1&&d.Blink.LastSpot==1,"Night two at Bell's, papers down: a blink, and someone is standing in the hall");{float tf=Time.time+1.5f;while(Time.time<tf&&!d.Blink.FigureShown)yield return null;}yield return new WaitForSeconds(.55f);yield return Shot("v25-blink-bell");
    t=Time.time+7;while(Time.time<t&&d.Blink.FigureShown)yield return null;Require(!d.Blink.FigureShown,"...gone after the next blink");d.Horror.ResetEncounter();}
   // -- the blink: night three, Route 9, a figure on the shoulder in the headlights
   {d.BeginShift(2);d.PaperOpen=false;yield return null;var L=d.Scene.LateRoute;int shows=d.Blink.Shows;
    d.Player.TeleportCar(L[1].position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(L[2].position-L[1].position)));yield return new WaitForSeconds(.4f);d.Player.StartEngine();yield return new WaitForSeconds(1.2f);
    string closest="";float best=99;float t=Time.time+30;int at=2;
    while(Time.time<t&&d.Blink.Shows==shows){var c=d.Scene.Car.position;if(at<L.Length-1&&FlatV(L[at].position-c).magnitude<8f)at++;var to=FlatV(L[at].position-c);
     d.Player.SmokeSteering=Mathf.Clamp(Vector3.SignedAngle(FlatV(d.Scene.Car.forward),to,Vector3.up)/28f,-1,1);d.Player.SmokeThrottle=d.Player.Speed<8?.7f:.05f;
     float dd=Vector3.Distance(d.Scene.View.transform.position,d.Blink.RoadSpot());if(dd<best&&dd>14f){best=dd;closest=d.Blink.RoadDebug;}if(dd<12f&&best<99)break;yield return null;}
    d.Player.SmokeThrottle=0;d.Player.SmokeSteering=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.8f);d.Player.SmokeBrake=false;
    Require(d.Blink.Shows==shows+1&&d.Blink.LastSpot==2,"Night three on Route 9: a blink, and someone is standing on the shoulder in the headlights ("+closest+")");}
   // -- the Correll branch
   {d.CorrellBranch=false;d.AllowBranchInTests=true;ServiceDialogue.ForcePick=2;
    d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(0);d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);
    d.Attempt(0,ServiceResult.Served);float t=Time.time+40;while(d.Busy&&Time.time<t)yield return null;ServiceDialogue.ForcePick=-1;
    Require(d.CorrellBranch,"Night one: telling Walter somebody ought to do something about that dog starts the Correll branch");
    d.BeginShift(1);d.PaperOpen=false;yield return null;yield return null;
    Require(d.Life.DogTransform&&!d.Life.DogTransform.gameObject.activeInHierarchy,"Night two: Rex is gone");
    var blood=p.transform.Find("V25 blood");Require(blood&&blood.gameObject.activeInHierarchy,"...and there is blood on the porch and in the hall");
    // V28: "both options will definitely kill you" - hand him the papers and go, and he lets you
    {int spared=d.CorrellSpared,catches=d.Walter.Catches;ServiceDialogue.ForcePick=0;d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(0,ServiceResult.Served);
     t=Time.time+40;while(d.Busy&&Time.time<t)yield return null;ServiceDialogue.ForcePick=-1;yield return new WaitForSeconds(4f);yield return Shot("v28-walter-spared");
     Require(!d.Walter.Chasing&&d.Phase==ServicePhase.Playing&&d.ResultAt(0)==ServiceResult.Served&&d.CorrellSpared==spared+1&&d.Walter.Catches==catches,"Night two: hand Walter the papers and go - he lets you (the door shuts; he stays behind it)");
     d.BeginShift(1);d.PaperOpen=false;yield return null;yield return null;}
    ServiceDialogue.ForcePick=1;d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(0,ServiceResult.Served);
    t=Time.time+40;while(d.Busy&&Time.time<t)yield return null;ServiceDialogue.ForcePick=-1;yield return Shot("v25-walter-door");
    Require(d.Walter.Chasing&&d.CorrellTurns>=1,"...ask him what he did to Rex: he tells you it's your turn and comes out after you");
    t=Time.time+14;while(Time.time<t&&d.Phase==ServicePhase.Playing)yield return null;
    Require(d.Phase==ServicePhase.Finished&&d.EndingText==ServiceScript.EndingWalter&&d.Walter.Catches>=1,"...stand there and he reaches you: the route ends with the Walter epilogue");yield return Shot("v25-walter-ending");
    // again - this time run for the car and drive
    d.BeginShift(1);d.PaperOpen=false;yield return null;yield return null;var road=FlatV(p.ApproachRoute[0]-p.ApproachRoute[p.ApproachRoute.Length-1]).normalized;
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(road));yield return new WaitForSeconds(.3f);
    ServiceDialogue.ForcePick=1;d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(0,ServiceResult.Served);
    t=Time.time+40;while(d.Busy&&Time.time<t)yield return null;ServiceDialogue.ForcePick=-1;Require(d.Walter.Chasing,"(Walter comes out again)");
    var car=d.Scene.Car;
    // get a start on him, then turn with the torch on him coming after you, running - then on to the car
    yield return Sprint(car.position-car.right*2.2f,true,8,()=>d.CanEnterCar||d.Phase!=ServicePhase.Playing||(d.Walter.AnimState=="Run"&&FlatV(d.Walter.Position-d.Scene.Walker.transform.position).magnitude>8f));
    {bool ran=d.Walter.AnimState=="Run";for(int k=0;k<2&&d.Walter.Chasing;k++){float tl=Time.time+.4f;while(Time.time<tl){var wp=d.Walter.Position+Vector3.up*1.1f;var dl=wp-d.Scene.View.transform.position;d.Player.SmokeLook(Mathf.Atan2(dl.x,dl.z)*Mathf.Rad2Deg,-Mathf.Atan2(dl.y,new Vector2(dl.x,dl.z).magnitude)*Mathf.Rad2Deg);yield return null;}yield return Shot("v25-walter-run-"+k);}
     Require(ran,"Walter runs - his own running stride, not a sped-up walk ("+d.Walter.AnimState+" at "+d.Walter.Speed.ToString("F1")+" m/s)");}
    yield return Sprint(car.position-car.right*2.2f,true,40,()=>d.CanEnterCar||d.Phase!=ServicePhase.Playing);
    if(d.CanEnterCar){d.Player.EnterCar();yield return new WaitForSeconds(.4f);d.Player.StartEngine();yield return new WaitForSeconds(1.2f);
     t=Time.time+6;while(Time.time<t&&d.Walter.Chasing){d.Player.SmokeThrottle=1;yield return null;}d.Player.SmokeThrottle=0;}
    Require(d.Phase==ServicePhase.Playing&&d.Walter.Escaped&&d.Walter.Catches==1,"...run for the car and drive: he stops in the road and you get away (closest "+d.Walter.Closest.ToString("F1")+" m)");
    // a close look at his run (by the porch light, torch on him, from the side)
    {var res=FindAnyObjectByType<ServiceResidents>();var w=res?res.Correll:null;
     if(w){d.BeginShift(0);d.PaperOpen=false;yield return null;res.Hold(0,true);w.SetActive(true);var o=Outward(p);var side=Vector3.Cross(Vector3.up,o);var at=p.Door.position+o*4.2f+side*1.5f;
      if(Physics.Raycast(at+Vector3.up*2f,Vector3.down,out var gh,5f,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore))at=gh.point;
      w.transform.SetPositionAndRotation(at,Quaternion.LookRotation(side));ServiceResidents.Animate(w,"Run",.72f);
      d.Player.SmokePlaceWalker(at+o*3.2f);yield return new WaitForSeconds(.6f);yield return Face(at+Vector3.up*1.0f);if(d.Scene.Flashlight&&!d.Scene.Flashlight.enabled)d.ToggleTorch();
      for(int k=0;k<4;k++){yield return new WaitForSeconds(.17f);yield return Shot("v25-walter-stride-"+k);}res.Hold(0,false);w.SetActive(false);}}
    d.CorrellBranch=false;d.AllowBranchInTests=false;d.BeginShift(0);d.PaperOpen=false;yield return null;}
  }
  // ---------------------------------------------------------------- V26 (playtest round 3)
  IEnumerator Knock26(ServiceProperty p){d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(p.Index,ServiceResult.Served);float tk=Time.time+15;while(d.Busy&&Time.time<tk)yield return null;}
  IEnumerator Leave26(ServiceProperty p){d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(p.Index,ServiceResult.LeftAtDoor);float t=Time.time+12;while(d.Busy&&Time.time<t)yield return null;}
  IEnumerator V26(){
   // -- 91 Latigo (Bell's), night two: walk up to the foot of his stairs and a book comes down them at you
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int falls=d.Books.StairFalls,thuds=d.Books.StairThuds;
    Require(d.Books.Flight(p),"Bell's stairs: the flight found (top "+d.Books.StairTop.ToString("F2")+", bottom "+d.Books.StairBottom.ToString("F2")+"; "+d.Books.FlightInfo+")");
    var down=FlatV(d.Books.StairBottom-d.Books.StairTop).normalized;var top=d.Books.StairTop+Vector3.up*.3f;
    int fr26=d.Scenes.Freezes;d.Player.SmokePlaceWalker(d.Books.StairBottom+down*4.2f);yield return new WaitForSeconds(.4f);yield return Face(top);yield return new WaitForSeconds(.6f);
    Require(d.Books.StairFalls==falls&&d.Scenes.Freezes==fr26+1,"...his landing in sight from across the room (within 5 m): the stairs freeze you - and nothing has fallen yet (freezes "+(d.Scenes.Freezes-fr26)+")");
    float t=Time.time+8;while(Time.time<t&&d.Books.StairFalls==falls){d.Player.SmokeFace(top);d.Player.SmokeWalk=FlatV(d.Scene.Walker.transform.position-d.Books.StairBottom).magnitude>1.4f?Vector2.up*.5f:Vector2.zero;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    Require(d.Books.StairFalls==falls+1,"Night two at Bell's: held there, a book comes off the landing at you ("+FlatV(d.Scene.Walker.transform.position-d.Books.StairBottom).magnitude.ToString("F1")+" m from the bottom stair)");
    yield return new WaitForSeconds(.95f);yield return Shot("v26-stair-book-falling");
    t=Time.time+8;while(Time.time<t&&d.Notice!=ServiceScript.StairBook)yield return null;var bk=d.Books.StairBook;
    Require(bk&&bk.position.y<d.Books.StairTop.y-1f&&d.Books.StairThuds>=thuds+2,"...and it tumbles down the flight, a thud on the stairs ("+(d.Books.StairThuds-thuds)+" thuds, comes to rest "+(bk?(bk.position.y-d.Books.StairBottom.y).ToString("F2"):"-")+" m above the bottom stair, "+(bk?FlatV(bk.position-d.Books.StairBottom).magnitude.ToString("F1"):"-")+" m along)");
    Require(d.Books.TreadsUsed,"...bouncing on the stairs' own treads (the baked tread collider), not the smooth walking ramp");
    if(bk){yield return Face(bk.position);yield return Shot("v26-stair-book-landed");}
    Require(d.Notice==ServiceScript.StairBook,"...and you say so ('"+d.Notice+"')");
    var held=d.Books.StairBook;d.BeginShift(1);d.PaperOpen=false;yield return null;var tr=p.GetComponentsInChildren<MeshCollider>(true).FirstOrDefault(c=>c.name=="V26 stair treads");
    Require(!held&&d.Books.StairBook==null&&!p.GetComponentsInChildren<Transform>(true).Any(x=>x.name=="V26 stair book")&&tr&&!tr.enabled,"...and the next shift the book is gone from the stairs and the treads are off again");}
   // -- 236 Millbrook (Harrow), night two: look back at the watcher and it comes at you across the room
   {d.BeginShift(1);d.PaperOpen=false;var p=d.Property(3);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return null;d.Horror.Begin(3);yield return new WaitForSeconds(.2f);
    int lunges=d.Horror.Lunges;float gap0=FlatV(d.Horror.Agent.transform.position-d.Scene.Walker.transform.position).magnitude;
    yield return Face(d.Horror.Agent.transform.position+Vector3.up*1.15f);
    float t=Time.time+5;while(Time.time<t&&d.Horror.Phase!=PursuitPhase.Attack){var a=d.Horror.Agent.transform.position+Vector3.up*1.15f;var dl=a-d.Scene.View.transform.position;d.Player.SmokeLook(Mathf.Atan2(dl.x,dl.z)*Mathf.Rad2Deg,-Mathf.Atan2(dl.y,new Vector2(dl.x,dl.z).magnitude)*Mathf.Rad2Deg);yield return null;}
    Require(d.Horror.Phase==PursuitPhase.Attack&&d.Horror.Lunges==lunges+1,"Look back at the watcher and it comes for you ("+gap0.ToString("F1")+" m off)");
    yield return new WaitForSeconds(.1f);yield return Shot("v26-watcher-lunge");
    t=Time.time+1.2f;while(Time.time<t&&d.Horror.Lunging)yield return null;yield return new WaitForSeconds(.08f);yield return Shot("v26-watcher-on-you");
    Require(d.Horror.LungeGap>3f&&d.Horror.LungeClosest<1.25f,"...across the room and into your face before it strikes ("+d.Horror.LungeGap.ToString("F1")+" m to "+d.Horror.LungeClosest.ToString("F2")+" m)");
    t=Time.time+5;while(Time.time<t&&d.Horror.Phase!=PursuitPhase.Caught)yield return null;Require(d.Horror.Phase==PursuitPhase.Caught,"...and it has you");
    t=Time.time+6;while(Time.time<t&&d.Horror.Caught)yield return null;d.Horror.ResetEncounter();}
   // -- Rex, hushed: walk right up to him (he lets you), pet him (you look down at him, he trots in), and he stays put after
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(0);var o=Outward(p);
    d.Player.SmokePlaceWalker(p.Door.position+o*11f);float t=Time.time+6;while(Time.time<t&&d.Life.Mode==ServiceLife.DogMode.Home)yield return null;
    t=Time.time+1.2f;while(Time.time<t)yield return null;d.Life.Hush();yield return new WaitForSeconds(1.8f);
    Require(d.Life.Mode==ServiceLife.DogMode.Hushed,"Rex out in the yard, hushed ("+d.Life.Mode+")");
    var dog0=d.Life.DogPosition;var from=dog0+FlatV(dog0-p.Door.position).normalized*4.5f;d.Player.SmokePlaceWalker(from);yield return new WaitForSeconds(.4f);
    t=Time.time+5;while(Time.time<t&&FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude>1.25f){d.Player.SmokeFace(d.Life.DogPosition+Vector3.up*.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    yield return new WaitForSeconds(.5f);float gave=FlatV(d.Life.DogPosition-dog0).magnitude;
    Require(gave<.35f&&FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude<1.45f,"Walk up to him: he lets you, he does not back away (moved "+gave.ToString("F2")+" m, now "+FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude.ToString("F2")+" m off you)");
    yield return Face(d.Life.PetPoint);Require(d.CanPetDog,"...and \"Pet Rex\" is offered there");int pets=d.Life.Pets;Require(d.TryPetDog(),"Pet him");
    float near=99,look=-1;bool shot=false;t=Time.time+4;float t0=Time.time;
    while(d.Busy&&Time.time<t){near=Mathf.Min(near,FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude);if(Time.time-t0>1.1f)look=Mathf.Max(look,Vector3.Dot(d.Scene.View.transform.forward,(d.Life.PetLook-d.Scene.View.transform.position).normalized));
     if(!shot&&Time.time-t0>1.3f){shot=true;yield return Shot("v26-pet-rex");}yield return null;}
    Require(d.Life.Pets==pets+1&&near<1f&&look>.96f,"...you look down at him as your hand goes to him, and he is right under it ("+near.ToString("F2")+" m, view on him "+look.ToString("F2")+", "+d.Life.PetStop+")");
    var after=d.Life.DogPosition;yield return new WaitForSeconds(2.2f);float drift=FlatV(d.Life.DogPosition-after).magnitude;
    Require(drift<.15f,"...and after, he stays where he is - no darting off (moved "+drift.ToString("F2")+" m)");
    // a sprint straight at him still makes him get out of the way
    var dn=d.Life.DogPosition;d.Player.SmokePlaceWalker(dn+FlatV(dn-p.Door.position).normalized*7f);yield return new WaitForSeconds(3.4f);dn=d.Life.DogPosition;float closest=99;
    t=Time.time+3;while(Time.time<t&&FlatV(dn-d.Scene.Walker.transform.position).magnitude>.6f){d.Player.SmokeFace(dn+Vector3.up*.5f);d.Player.SmokeSprint=true;d.Player.SmokeWalk=Vector2.up;closest=Mathf.Min(closest,FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude);yield return null;}
    d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;
    Require(FlatV(d.Life.DogPosition-dn).magnitude>.4f,"...but run straight at him and he gets out of your way (moved "+FlatV(d.Life.DogPosition-dn).magnitude.ToString("F2")+" m, closest "+closest.ToString("F2")+" m)");}
   // -- 108 Latigo (Morrow's), night two: wipe your feet and it makes no difference - something else wipes its feet behind you
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1,4})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(5);int wipes=d.SecondWipes;
    d.Player.SmokePlaceWalker(d.Doormat.position+Vector3.up*.08f);yield return new WaitForSeconds(.4f);Require(d.TryWipeFeet(),"Night two at Morrow's: wipe your feet on her mat");float t=Time.time+3;while(d.Busy&&Time.time<t)yield return null;
    Require(d.FeetWiped&&d.EncounterTonight(5),"...and it makes no difference: something still comes for you there tonight");
    yield return Knock26(p);if(d.Life)d.Life.OpenDoor(p,true);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);
    t=Time.time+5;while(Time.time<t&&d.Notice!=ServiceScript.SecondWipe)yield return null;
    Require(d.SecondWipes==wipes+1&&d.Notice==ServiceScript.SecondWipe,"...once you are in, somebody else wipes their feet on her mat behind you ('"+d.Notice+"')");
    d.Attempt(5,ServiceResult.LeftAtDoor);t=Time.time+8;while(d.Busy&&Time.time<t)yield return null;yield return new WaitForSeconds(.5f);
    Require(d.Horror.Active&&d.Horror.PropertyIndex==5,"...leave the papers upstairs and it comes for you anyway");d.Horror.ResetEncounter();}
   // -- Bell's night-two ambush when you go straight back to the car and get in (it used to be called off when you did)
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int am=d.Horror.ReturnAmbushes;var R=p.ApproachRoute;
    yield return Knock26(p);yield return Leave26(p);d.Horror.ResetEncounter();d.Horror.ArmReturnAmbush();
    var carAt=Along25(R,5.5f);d.Player.TeleportCar(carAt+Vector3.up*.3f,Quaternion.LookRotation(FlatV(R[0]-carAt)));yield return new WaitForSeconds(.5f);
    var car=d.Scene.Car;d.Player.SmokePlaceWalker(car.position-car.right*2.2f);yield return new WaitForSeconds(.4f);yield return Face(car.position);
    Require(d.CanEnterCar,"Back at the car from Bell's ("+Vector3.Distance(car.position,p.Door.position).ToString("F0")+" m from his door)");d.Player.EnterCar();d.Player.StartEngine(); // the engine turning over as it comes
    float t=Time.time+10;while(Time.time<t&&d.Horror.ReturnAmbushes==am)yield return null;bool stalled=d.Player.IgnitionDelayPending;
    Require(d.Horror.ReturnAmbushes==am+1,"...get in the car and his door still bangs open behind you ("+d.Horror.ReturnState+")");
    Require(!stalled,"...and with the engine already started, no failed ignition is left waiting for the next stop");
    yield return new WaitForSeconds(1.2f);yield return Shot("v26-bell-from-the-car");if(!d.Player.EngineRunning&&!d.Player.IsStarting)d.Player.StartEngine();
    t=Time.time+16;while(Time.time<t&&d.Horror.Active&&!d.Horror.Caught){d.Player.SmokeThrottle=d.Player.EngineRunning?1:0;yield return null;}d.Player.SmokeThrottle=0;
    Require(!d.Horror.Caught&&d.Horror.Phase==PursuitPhase.Escaped,"...it comes for the car; start it and drive and you get away ("+d.Horror.Phase+")");
    d.Player.SmokeBrake=true;yield return new WaitForSeconds(.8f);d.Player.SmokeBrake=false;d.Horror.ResetEncounter();}
  }
  // ---------------------------------------------------------------- V27 (playtest round 4)
  IEnumerator WaitFor(Func<bool> f,float s){float t=Time.time+s;while(Time.time<t&&!f())yield return null;}
  IEnumerator V27(){
   // -- the jumpscare: the watcher across the room - its head in your face, then black
   {d.BeginShift(1);d.PaperOpen=false;var p=d.Property(3);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return null;d.Horror.Begin(3);yield return new WaitForSeconds(.2f);int plays=d.Scare.Plays;
    yield return Face(d.Horror.Agent.transform.position+Vector3.up*1.15f);float near=99;float t=Time.time+6;
    while(Time.time<t&&d.Horror.Phase!=PursuitPhase.Caught){var a=d.Horror.Agent.transform.position+Vector3.up*1.15f;var dl=a-d.Scene.View.transform.position;if(!d.Scare.Playing)d.Player.SmokeLook(Mathf.Atan2(dl.x,dl.z)*Mathf.Rad2Deg,-Mathf.Atan2(dl.y,new Vector2(dl.x,dl.z).magnitude)*Mathf.Rad2Deg);
     if(d.Scare.Playing){near=Mathf.Min(near,d.Scare.FaceGap);if(near<.8f&&!shotScare){shotScare=true;yield return Shot("v27-jumpscare-watcher");}}yield return null;}
    Require(d.Scare.Plays==plays+1&&near<.7f,"Look at the watcher: it lunges and its head is in your face ("+near.ToString("F2")+" m from your eyes)");
    Require(d.Horror.Phase==PursuitPhase.Caught,"...then black, and the capture card");t=Time.time+6;while(Time.time<t&&d.Horror.Caught)yield return null;d.Horror.ResetEncounter();shotScare=false;}
   // -- a pursuer that reaches you: Morrow's - stand still on the landing
   {d.BeginShift(1);d.PaperOpen=false;var p=d.Property(5);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return null;d.Horror.Begin(5);int plays=d.Scare.Plays;
    yield return WaitFor(()=>d.Scare.Plays>plays,25f);yield return new WaitForSeconds(.15f);yield return Shot("v27-jumpscare-pursuer");
    Require(d.Scare.Plays==plays+1&&d.Scare.FaceGap<.8f,"Morrow's pursuer catches you standing still: a jumpscare ("+d.Scare.FaceGap.ToString("F2")+" m; "+d.Scare.Pin+")");yield return WaitFor(()=>!d.Horror.Caught,8f);d.Horror.ResetEncounter();}
   // -- Bell's, night two: at the foot of the stairs it stands on the landing, you cannot move; then the book; then its page
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int fr=d.Scenes.Freezes,falls=d.Books.StairFalls;
    Require(d.Books.Flight(p),"Bell's stairs found");var down=FlatV(d.Books.StairBottom-d.Books.StairTop).normalized;var top=d.Books.StairTop+Vector3.up*.3f;
    d.Player.SmokePlaceWalker(d.Books.StairBottom+down*4f);yield return new WaitForSeconds(.4f);yield return Face(top);
    float t=Time.time+8;while(Time.time<t&&d.Scenes.Freezes==fr){d.Player.SmokeFace(top);d.Player.SmokeWalk=FlatV(d.Scene.Walker.transform.position-d.Books.StairBottom).magnitude>1.6f?Vector2.up*.5f:Vector2.zero;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    yield return new WaitForSeconds(1.6f);bool held=d.Busy;float shook=d.Dread.HandShake;var e=d.Scene.Entity;bool there=e.activeInHierarchy&&Vector3.Distance(e.transform.position,d.Books.StairTop)<1f;yield return Shot("v27-bell-landing");
    var before=d.Scene.Walker.transform.position;d.Player.SmokeWalk=Vector2.up;yield return new WaitForSeconds(.8f);d.Player.SmokeWalk=Vector2.zero;float moved=FlatV(d.Scene.Walker.transform.position-before).magnitude;
    Require(d.Scenes.Freezes==fr+1&&held&&there&&moved<.15f&&shook>.5f,"Bell's stairs: it is on the landing and you cannot move, and your hand shakes (held "+held+", on the landing "+there+", moved "+moved.ToString("F2")+" m, shaking "+shook.ToString("F2")+")");
    yield return WaitFor(()=>d.Books.StairFalls>falls,10f);yield return WaitFor(()=>d.Notice==ServiceScript.StairBook,10f);
    Require(!e.activeInHierarchy&&!d.Busy&&d.Books.StairBook,"...it goes, and the book comes down the stairs");
    var bk=d.Books.StairBook;yield return WaitFor(()=>!d.Busy,6f);yield return new WaitForSeconds(.6f);
    // stand on clear floor about a metre from where the book came to rest (it tumbles a little differently each time)
    {var from=FlatV(d.Scene.Walker.transform.position-bk.position).normalized;Vector3 spot=bk.position+from*1.1f;for(int k=0;k<12;k++){var dv=Quaternion.Euler(0,k*30,0)*from;var c2=bk.position+dv*1.1f;
      if(UnityEngine.AI.NavMesh.SamplePosition(c2,out var nh,.35f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(nh.position.y-bk.position.y)<.5f&&ServiceInteraction.Clear(nh.position+Vector3.up*1.5f,bk.position+Vector3.up*.05f,null,d.Scene.Walker.transform)){spot=nh.position;break;}}
     d.Player.SmokePlaceWalker(spot);}
    yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(bk.position);yield return null;}
    {var to=bk.position-d.Scene.View.transform.position;Require(d.Scenes.CanReadPage,"\"Read the book\" at your feet ("+to.magnitude.ToString("F2")+" m, facing "+Vector3.Dot(d.Scene.View.transform.forward,to.normalized).ToString("F2")+", busy "+d.Busy+", horror "+d.Horror.Active+")");}d.Scenes.ReadPage();yield return new WaitForSeconds(.5f);yield return Shot("v27-bell-page");
    Require(d.Scenes.PageOpen&&ServiceScript.BellPage.ToLowerInvariant().Contains("don't come back"),"...in his hand: don't come back");d.Scenes.SmokeClosePage();yield return null;Require(!d.Scenes.PageOpen&&!d.Busy,"...put it down");}
   // -- Bell's night-two ambush: out of his front door, where you can see it, and it comes for you
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int am=d.Horror.ReturnAmbushes;
    yield return Knock26(p);yield return Leave26(p);d.Horror.ResetEncounter();d.Horror.ArmReturnAmbush();
    var o=Outward(p);var R=p.ApproachRoute;d.Player.SmokePlaceWalker(p.Door.position+o*2.6f);yield return new WaitForSeconds(2.2f);
    float t=Time.time+16;while(Time.time<t&&d.Horror.ReturnAmbushes==am){var dn=FlatV(R[0]-d.Scene.Walker.transform.position);d.Player.SmokeFace(d.Scene.Walker.transform.position+dn+Vector3.up*1.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    Require(d.Horror.ReturnAmbushes==am+1,"Bell's ambush when you leave");var a0=d.Horror.Agent.transform.position;float fromDoor=FlatV(a0-p.OpeningCentre).magnitude;
    float closest=99;t=Time.time+9;while(Time.time<t&&!d.Horror.Caught){closest=Mathf.Min(closest,FlatV(d.Horror.Agent.transform.position-d.Scene.Walker.transform.position).magnitude);if(closest<3f)break;yield return null;}
    Require(fromDoor<2.2f&&closest<3f,"...it comes out of his front door ("+fromDoor.ToString("F1")+" m from it) and reaches you on the drive (closest "+closest.ToString("F1")+" m)");yield return WaitFor(()=>!d.Horror.Caught&&!d.Horror.Active,10f);d.Horror.ResetEncounter();}
   // -- Vale's, night one: leave the front door open and it comes in; shut it and it hits the door
   {ServiceScenes27.RulesInTests=true;d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(1);if(d.Life)d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);int warn=d.Scenes.DoorWarnings,deaths=d.Scenes.DoorDeaths;
    yield return WaitFor(()=>d.Horror.Active,26f);Require(d.Scenes.DoorWarnings==warn+1&&d.Scenes.DoorDeaths==deaths+1&&d.Horror.Active&&d.Horror.PropertyIndex==1,"Vale's: stay in with the front door open - a warning, then it comes in through the door");
    yield return WaitFor(()=>d.Horror.Caught,12f);yield return WaitFor(()=>!d.Horror.Caught,8f);d.Horror.ResetEncounter();
    d.BeginShift(0);d.PaperOpen=false;yield return null;if(d.Life)d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*2.2f);
    yield return WaitFor(()=>d.Scenes.DoorWarnings>warn+1,14f);if(d.Life)d.Life.OpenDoor(p,false);yield return WaitFor(()=>d.Notice==ServiceScript.ValeDoorShut,6f);yield return new WaitForSeconds(9f);
    Require(d.Notice==ServiceScript.ValeDoorShut||!d.Horror.Active,"...shut it after the warning and something hits it from outside - and nothing comes in");Require(!d.Horror.Active,"(nothing came in)");ServiceScenes27.RulesInTests=false;d.Horror.ResetEncounter();}
   // -- the hospital pages you at the start of the night
   {d.BeginShift(0);d.PaperOpen=false;yield return null;yield return WaitFor(()=>d.Scenes.LastPager==ServiceScript.Pager0,16f);Require(d.Scenes.LastPager==ServiceScript.Pager0,"Night one: St. Brigid's pages you about Sofia");}
   // -- the last house: the page, the dark, her - and the jumpscare, then the ending
   {ServiceBlink.QuietInTests=true;d.BeginShift(2);d.PaperOpen=false;yield return null;var p=d.Property(2);int fin=d.Scenes.Finales,plays=d.Scare.Plays; // V29: June has her own tests
    {int f0=d.Scenes.Finales;yield return Knock26(p);if(d.Life)d.Life.OpenDoor(p,true);yield return Leave26(p);Require(d.ResultAt(2)==ServiceResult.Pending&&d.Scenes.Finales==f0,"Night three: home waits - the papers do not go down at 1 County Route 9 while Vale's is still on the docket");}
    d.Docket.Find(e=>e.Property==1).Result=ServiceResult.Served;d.BeginShift(2);d.PaperOpen=false;d.Docket.Find(e=>e.Property==1).Result=ServiceResult.Served;yield return null;
    yield return Knock26(p);if(d.Life)d.Life.OpenDoor(p,true);yield return Leave26(p);ServiceBlink.QuietInTests=false;
    yield return WaitFor(()=>d.Scare.Plays>plays,45f);yield return new WaitForSeconds(.2f);yield return Shot("v27-finale-jumpscare");
    Require(d.Scenes.Finales==fin+1&&d.Scare.Plays==plays+1&&d.Scenes.LastPager.Contains("passed away")&&d.Scenes.Summons>=1,"1 County Route 9: the summons, the last page, the dark, and the jumpscare");
    yield return WaitFor(()=>d.Phase==ServicePhase.Finished,12f);yield return new WaitForSeconds(1f);yield return Shot("v27-ending");
    Require(d.Phase==ServicePhase.Finished&&d.EndingText!=null&&d.EndingText.Contains("Sofia Lowell"),"...and the ending");}
   // -- chapters: the nights reached stay open after an ending
   {Require(d.ReachedNight>=2,"Every night reached opens in CHAPTERS, the ending included ("+d.ReachedNight+")");d.StartChapter(1);d.PaperOpen=false;yield return null;Require(d.NightIndex==1&&d.Phase==ServicePhase.Playing,"CHAPTERS starts night two");}
   // -- Bell's "knock hard"
   {ServiceDirector.HardKnockInTests=true;d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(4);d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);
    d.Attempt(4,ServiceResult.Served);yield return WaitFor(()=>!d.Busy,8f);Require(d.Notice==ServiceScript.BellKnockSoft&&!d.AccessGranted(4),"Bell's, night one: a knock he does not hear ('"+d.Notice+"')");
    d.Attempt(4,ServiceResult.Served);yield return WaitFor(()=>d.Dialogue.Active,10f);Require(d.Dialogue.Active&&d.AccessGranted(4),"...knock hard and he comes");
    {float hu=Time.time+8;while(Time.time<hu&&!(d.Dialogue.Active&&d.Dialogue.Choices.Length==0&&d.Dialogue.Line.Length>0))yield return null;yield return null;yield return null;
     bool hint=d.HUD.GetComponentsInChildren<UnityEngine.UI.Text>(false).Any(x=>x.text=="E   NEXT"&&x.enabled);Require(hint,"While he talks: \"E  NEXT\" shows under the line (speaker '"+d.Dialogue.Speaker+"')");}float t=Time.time+40;while(d.Busy&&Time.time<t)yield return null;ServiceDirector.HardKnockInTests=false;}
   // -- the mark over the next drive, on the road
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(0);var R=p.ApproachRoute;var road=FlatV(R[0]-R[2]).normalized;var side=Vector3.Cross(Vector3.up,road);
    d.Player.TeleportCar(R[0]+side*40f+Vector3.up*.3f,Quaternion.LookRotation(-side));yield return new WaitForSeconds(1.2f);yield return Shot("v27-guide-marker");
    Require(d.Marker.Showing,"On the road: a mark over the next drive ("+d.Marker.Point.ToString("F0")+")");}
   // -- a mailbox goes over when you hit it
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(0);var mb=p.Mailbox;int k=d.Player.Knocked;
    var R=p.ApproachRoute;var road=Vector3.Cross(Vector3.up,FlatV(R[2]-R[0]).normalized);var start=mb.position+road*16f;if(Physics.Raycast(start+Vector3.up*10f,Vector3.down,out var gh,30f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore))start.y=gh.point.y;
    var dir=FlatV(mb.position-start).normalized;d.Player.TeleportCar(start+Vector3.up*.3f,Quaternion.LookRotation(dir));yield return new WaitForSeconds(.5f);d.Player.StartEngine();yield return new WaitForSeconds(1.2f);
    float t=Time.time+6;while(Time.time<t&&d.Player.Knocked==k){var dl=FlatV(mb.position-d.Scene.Car.position);d.Player.SmokeSteering=Mathf.Clamp(Vector3.SignedAngle(FlatV(d.Scene.Car.forward),dl,Vector3.up)/20f,-1,1);d.Player.SmokeThrottle=.8f;yield return null;}
    d.Player.SmokeThrottle=0;d.Player.SmokeSteering=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.8f);d.Player.SmokeBrake=false;
    Require(d.Player.Knocked==k+1&&Vector3.Angle(mb.up,Vector3.up)>45f,"Hit a mailbox and it goes over, with a crunch (last obstruction "+d.Player.LastVehicleObstruction+", "+FlatV(mb.position-d.Scene.Car.position).magnitude.ToString("F1")+" m off it)");d.BeginShift(0);d.PaperOpen=false;yield return null;Require(Vector3.Angle(mb.up,Vector3.up)<5f,"...and it is back up the next night");}
   // -- owls up in the trees (heard well past the 42 m the ordinary sources reach)
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(0);d.Player.SmokePlaceWalker(p.ApproachRoute[0]);yield return new WaitForSeconds(.5f);int o=d.Ambience.Owls;d.Ambience.SmokeOwlNow();yield return new WaitForSeconds(.3f);
    var s=d.Audio.LastFar;float dist=s?Vector3.Distance(s.transform.position,d.Scene.View.transform.position):0;
    Require(d.Ambience.Owls==o+1&&s&&s.clip&&s.clip.name.StartsWith("Owl_")&&s.isPlaying&&dist>20f&&dist<s.maxDistance*.5f,"Outside at night: an owl up in the trees ("+(s&&s.clip?s.clip.name:"none")+", "+dist.ToString("F0")+" m off, carries to "+(s?s.maxDistance:0).ToString("F0")+" m)");}
   // -- glossy things reflect the night, not a day sky: Morrow's hall mirror is no brighter than the wall beside it
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(5);var m=p.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.StartsWith("hall-mirror"));
    if(m){var r=m.GetComponentsInChildren<Renderer>().First();var c=r.bounds.center;var n=r.bounds.size.x<r.bounds.size.z?Vector3.right:Vector3.forward;var eye=c+n*1.6f;if(Physics.Raycast(c+n*.05f,n,1.6f,~0,QueryTriggerInteraction.Ignore))eye=c-n*1.6f;
     {float pt=Time.time+30;while(Time.time<pt&&(string.IsNullOrEmpty(d.Scenes.LastPager)||!string.IsNullOrEmpty(d.Notice)))yield return null;}
     d.Player.SmokePlaceWalker(new Vector3(eye.x,p.Door.position.y,eye.z));yield return new WaitForSeconds(.4f);yield return Face(c+Vector3.up*.05f);yield return new WaitForSeconds(.3f);yield return Shot("v27-mirror");
     // from the side with the torch off - where the day sky used to show
     var side=Vector3.Cross(Vector3.up,(eye-c).normalized);var eye2=c+(eye-c).normalized*1.3f+side*1.1f;d.Player.SmokePlaceWalker(new Vector3(eye2.x,p.Door.position.y,eye2.z));bool torch=d.Scene.Flashlight&&d.Scene.Flashlight.enabled;if(torch)d.ToggleTorch();
     yield return new WaitForSeconds(.4f);yield return Face(c);yield return new WaitForSeconds(.3f);yield return Shot("v27-mirror-side");
     {float was=RenderSettings.reflectionIntensity;RenderSettings.reflectionIntensity=1;yield return null;yield return Shot("v27-mirror-side-as-before");RenderSettings.reflectionIntensity=was;}if(torch)d.ToggleTorch();}
    Require(RenderSettings.reflectionIntensity<=.3f,"At night a mirror reflects the dark, not a day sky (reflection intensity "+RenderSettings.reflectionIntensity.ToString("F2")+")");}
   // -- the torch on a face: Walter in his doorway is lit, not burned white (the iris counts people, not the wall behind)
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(0);d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);
    if(d.Scene.Flashlight&&!d.Scene.Flashlight.enabled)d.ToggleTorch();d.Attempt(0,ServiceResult.Served);yield return WaitFor(()=>d.Dialogue.Active,12f);
    // whoever is standing in the doorway talking to you: the drawn head (a skinned head mesh) nearest the door
    // (he calls from inside first - "Hold on, I'm coming" - so wait for him to reach the door)
    SkinnedMeshRenderer headMesh=null;{float until=Time.time+15;while(Time.time<until&&!headMesh){float best=2.6f;foreach(var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)){if(!r.enabled||!r.gameObject.activeInHierarchy||!r.name.ToLowerInvariant().Contains("head"))continue;if(r.transform.IsChildOf(d.Scene.View.transform)||(d.Scene.Walker&&r.transform.IsChildOf(d.Scene.Walker.transform)))continue;float dd=FlatV(r.bounds.center-p.Door.position).magnitude;if(dd<best){best=dd;headMesh=r;}}if(!headMesh)yield return new WaitForSeconds(.2f);}}
    var w=headMesh?headMesh.gameObject:null;float face=99,sc=1;
    if(w){ServiceTorchExposure.Trace=true;System.Func<Vector3> at=()=>headMesh.bounds.center;
     // stand a step and a half in front of him, wherever he stopped, and put the torch on his face
     {var o=Outward(p);var spot=at()+o*1.8f;if(Physics.Raycast(spot+Vector3.up*1.5f,Vector3.down,out var gh,4f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore))spot=gh.point;d.Player.SmokePlaceWalker(spot);}
     float t=Time.time+4;var fl0=d.Scene.Flashlight;while(Time.time<t){d.Player.SmokeFace(at());if(fl0&&Vector3.Angle(fl0.transform.forward,at()-fl0.transform.position)<10f&&Time.time>t-3.2f)break;yield return null;}
     yield return new WaitForSeconds(.7f);face=Vector3.Distance(at(),d.Scene.View.transform.position);sc=d.TorchExposure.Scale;yield return Shot("v27-walter-torch");}
    var te=d.TorchExposure;var fl=d.Scene.Flashlight;Require(w&&face<3.5f&&sc<.5f,"Torch on Walter's face at "+face.ToString("F1")+" m ("+(w?w.name:"nobody at the door")+") eases to "+(sc*100).ToString("F0")+"% (was full power) [iris dist "+(te?te.LastDistance:-1).ToString("F2")+" figures "+(te?te.Figures:-1)+" updates "+(te?te.Updates:-1)+" torch "+(fl?fl.enabled+" "+fl.intensity.ToString("F1")+" fwd "+fl.transform.forward.ToString("F2")+" cam "+d.Scene.View.transform.forward.ToString("F2"):"none")+"] "+(te?te.Why:""));ServiceTorchExposure.Trace=false;
    float tt=Time.time+40;while(d.Busy&&Time.time<tt)yield return null;}
   // -- Rex is a big shepherd now
   Require(d.Life.DogTransform&&d.Life.DogTransform.localScale.y>1.1f,"Rex is a full-size shepherd (x"+(d.Life.DogTransform?d.Life.DogTransform.localScale.y:0).ToString("F2")+")");
  }
  bool shotScare;
  // ---------------------------------------------------------------- V28 (a friend's playtest and story notes)
  IEnumerator FaceAt(Vector3 at,float secs=.6f){float t=Time.time+secs;while(Time.time<t){d.Player.SmokeFace(at);yield return null;}}

  // ---- V29: the story made plain (notes, recaps, the glance at each paper, who it was, June), night three harder, the
  //      night-one hints and a night started the way a player starts it
  static bool ReportButton()=>UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Any(b=>b.gameObject.activeInHierarchy&&b.name=="Continue to the next shift");
  static bool AnyButton(string n)=>UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Any(b=>b.gameObject.activeInHierarchy&&b.name==n);
  static bool HudHas(string s)=>UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Any(t=>t.gameObject.activeInHierarchy&&t.text.Contains(s));
  static bool HudText(string s)=>UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Any(t=>t.gameObject.activeInHierarchy&&t.text==s);
  IEnumerator MirrorShot(string name){yield return new WaitForEndOfFrame();var tex=d.Vehicle.MirrorTexture;var prev=RenderTexture.active;RenderTexture.active=tex;var shot=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);shot.Apply();RenderTexture.active=prev;File.WriteAllBytes(Path.Combine(dir,name+".png"),shot.EncodeToPNG());Destroy(shot);}
  IEnumerator TitleProbe(){var log=new List<string>();
   for(int pass=0;pass<3;pass++){if(pass==2){d.BeginShift(1);yield return new WaitForSeconds(3f);}
    if(pass<2&&d.Presentation){var pt=typeof(ServicePresentation);pt.GetField("introElapsed",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(d.Presentation,0f);pt.GetField("skipped",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(d.Presentation,false);}
    if(Environment.GetCommandLineArgs().Contains("-probeNoHud")){var hud=FindAnyObjectByType<ServiceHUD>();if(hud)hud.enabled=false;}if(Environment.GetCommandLineArgs().Contains("-probeNoMenus")){var mn=FindAnyObjectByType<ServiceMenus>();if(mn)mn.enabled=false;}
    d.Title();float t0=Time.realtimeSinceStartup,last=t0;int g0=System.GC.CollectionCount(0);bool intro=true;int shot=-9;
    while(Time.realtimeSinceStartup<t0+9f){yield return null;float now=Time.realtimeSinceStartup,dt=now-last;last=now;
     bool iv=d.Presentation&&d.Presentation.IntroVisible;int gc=System.GC.CollectionCount(0);int sh=d.Presentation?d.Presentation.ShotIndex:-1;
     if(dt>.05f||iv!=intro||gc!=g0||sh!=shot)log.Add($"pass {pass} t {now-t0:F2} dt {dt*1000:F0} ms intro {iv} shot {sh} gc+{gc-g0} heap {System.GC.GetTotalMemory(false)/1048576} MB phase {d.Phase} frame {Time.frameCount}");
     intro=iv;g0=gc;shot=sh;}
    {var hud=FindAnyObjectByType<ServiceHUD>(FindObjectsInactive.Include);if(hud)hud.enabled=true;var mn=FindAnyObjectByType<ServiceMenus>(FindObjectsInactive.Include);if(mn)mn.enabled=true;}}
   File.WriteAllLines(Path.Combine(dir,"title-probe.txt"),log);}
  IEnumerator BrakeProbe(){var log=new List<string>();var lamp=d.Vehicle.BrakeLamp;var ent=d.Scene.Entity;var car=d.Scene.Car;var view=d.Scene.View;var p0=ent.transform.position;var r0=ent.transform.rotation;ServiceOmens.BrakeHold=999f;
   var gr=d.Vehicle.MirrorGlass.GetComponent<Renderer>();var mvp=view.WorldToViewportPoint(d.Vehicle.MirrorPoint);log.Add("glass bounds "+(gr?gr.bounds.size.ToString("F3"):"-")+" local scale "+d.Vehicle.MirrorGlass.lossyScale+" in view "+mvp+" fov "+view.fieldOfView+" glances "+d.Omens.MirrorGlances);
   System.Func<Vector3,float,IEnumerator> Hold=null;Hold=(pt,s)=>HoldLook(pt,s);
   {float g=ServiceVehiclePresentation.MirrorGain;yield return HoldPull(d.Vehicle.MirrorPoint,1.2f);yield return Shot("probe-glance-gain"+g);}
   d.Vehicle.SetMirrorGain(ServiceVehiclePresentation.MirrorGain);yield return MirrorShot("probe-mirror-night2");
   // close behind (night three)
   var near=car.position-car.forward*ServiceOmens.NearBack;near.y=p0.y;ent.transform.SetPositionAndRotation(near,r0);
   {var vs=d.Scene.EntityVariants;int was=-1;if(vs!=null)for(int i=0;i<vs.Length;i++)if(vs[i].activeSelf)was=i;int nv=Mathf.Clamp(d.Property(1).CreatureVariant,0,vs!=null?vs.Length-1:0);if(vs!=null)for(int i=0;i<vs.Length;i++)vs[i].SetActive(i==nv);
    float sag=ServiceOmens.NearSag*(nv==3?1f:ServiceOmens.PaleSag);d.Vehicle.BrakeLampSag=sag;yield return HoldPull(d.Vehicle.MirrorPoint,1.2f);yield return MirrorShot("probe-near-v"+nv+"-sag"+sag.ToString("F2"));yield return Shot("probe-glance-near");
    if(vs!=null&&was>=0)for(int i=0;i<vs.Length;i++)vs[i].SetActive(i==was);}
   d.Vehicle.BrakeLampSag=1f;d.Player.FovPull=0;
   // the treeline figure of night one: 26 m ahead at the lane edge, with and without the soft key
   {var tv=d.Scene.EntityVariants;int twas=-1;if(tv!=null){for(int i=0;i<tv.Length;i++)if(tv[i].activeSelf)twas=i;for(int i=0;i<tv.Length;i++)tv[i].SetActive(i==0);}
    var at=car.position+car.forward*26f+car.right*2.2f;if(Physics.Raycast(at+Vector3.up*20f,Vector3.down,out var gh,40f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore))at.y=gh.point.y;var face=car.position-at;face.y=0;ent.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face));
    var ahead=car.position+car.forward*26f+Vector3.up*1.1f;yield return Hold(ahead,.9f);yield return Shot("probe-treeline-nokey");
    {float kk=ServiceOmens.GlimpseKey;d.Omens.KeyOn(at);yield return Hold(ahead,.5f);yield return Shot("probe-treeline-key"+kk);d.Omens.KeyOff();}if(tv!=null&&twas>=0)for(int i=0;i<tv.Length;i++)tv[i].SetActive(i==twas);}
   ent.transform.SetPositionAndRotation(p0,r0);yield return Hold(d.Vehicle.MirrorPoint,.5f);
   File.WriteAllLines(Path.Combine(dir,"brake-probe.txt"),log);yield return new WaitForSeconds(.3f);}
  IEnumerator HoldPull(Vector3 pt,float s){float u=Time.time+s;while(Time.time<u){d.Player.FovPull=ServiceOmens.GlanceFov;d.Player.FocusOn(pt,1f);yield return null;}}
  IEnumerator HoldLook(Vector3 pt,float s){float u=Time.time+s;while(Time.time<u){d.Player.FocusOn(pt,1f);yield return null;}}
  // V30: the road pass (roof taps, brownout, radio drift, the brake-light figure, the creature that watches you go)
  IEnumerator V30Road(){
   // -- V30 round 34 (glitchy models - Sofia/June, night three): the girl is posed by her legacy idle, never culled, held still; off-screen her head tilt cannot pile up
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var gb=d.Blink;var gcv=d.Scene.View.transform;var gat=gcv.position-gcv.forward*3f;gat.y=d.Scene.Walker.transform.position.y;
    yield return gb.BlinkTo(gat,true);yield return null;yield return null;var ghd=gb.FigureHead;var gla=gb.Legacy;Quaternion gq0=ghd?ghd.rotation:Quaternion.identity;yield return null;yield return null;yield return null;float gturn=ghd?Quaternion.Angle(gq0,ghd.rotation):999f;
    bool gstill=gla&&gla.isPlaying&&gla.cullingType==AnimationCullingType.AlwaysAnimate;yield return gb.BlinkTo(Vector3.zero,false);
    Require(ghd&&gstill&&gturn<3f,"The girl (Sofia/June) holds still off-screen: her legacy idle plays, never culled, and her head does not spin ("+gturn.ToString("F1")+" deg over 3 frames, playing "+gstill+")");}
   // -- V30 round 33: achievements - earned from what the game counts, kept under the test keys, a card shows, the title lists them
   {d.BeginShift(0);d.PaperOpen=false;yield return null;ServiceAchievements.Forget("watcher");d.Say(ServiceScript.LookAwaySurvived);float tw=Time.unscaledTime+2f;while(Time.unscaledTime<tw&&!ServiceAchievements.Has("watcher"))yield return null;
    bool got=ServiceAchievements.Has("watcher");bool card=ServiceAchievements.ToastShowing;bool kept=PlayerPrefs.GetInt("SERVICE.test.ach.watcher",0)==1;
    ServiceAchievements.OpenList();yield return null;yield return null;bool open=ServiceAchievements.ListOpen;ServiceAchievements.CloseList();yield return null;yield return null;yield return null;
    Require(ServiceAchievements.All.Length>=16&&got&&card&&kept&&open,"Achievements: earned when it happens ("+got+"), a card slides in ("+card+"), kept under the test keys ("+kept+"), the list opens ("+open+")");}
   // -- V30 round 30: inside a thicket the torch closes down (leaves at the lens blew out to a white disc); out of it, it opens again
   {d.BeginShift(0);d.PaperOpen=false;yield return null;ServiceBrushZone bush=null;foreach(var z in ServiceBrushZone.Active)if(z&&z.name.StartsWith("TreeCreator_Bush")){bush=z;break;}
    if(bush){var torch=d.Scene.Flashlight;if(torch&&!torch.enabled)d.ToggleTorch();d.Player.SmokePlaceWalker(bush.Center+Vector3.up*.1f);yield return new WaitForSeconds(1.2f);var te=d.TorchExposure;bool inside=te.InThicket;float sIn=te.Scale;
     d.Player.SmokePlaceWalker(d.Scene.Depot.position+Vector3.up*.1f);yield return new WaitForSeconds(1.2f);bool outside=!te.InThicket;
     Require(inside&&sIn<.2f&&outside,"Inside a thicket the torch closes down as for a near surface, and opens again outside (inside "+inside+", exposure "+sIn.ToString("F2")+", out "+outside+")");}
    else Require(false,"A thicket bush with a brush zone exists for the torch test");}
   // -- V30 round 30: "Enter vehicle" only facing the car (outside a chase)
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var car=d.Scene.Car;if(d.Player.InCar){d.Player.StopEngine();d.Player.TryExitCar();yield return new WaitForSeconds(.5f);}
    var spot=car.position+car.right*2.6f;d.Player.SmokePlaceWalker(spot);yield return new WaitForSeconds(.3f);d.Player.SmokeFace(spot+car.right*10f);yield return new WaitForSeconds(.4f);bool away=d.CanEnterCar;
    d.Player.SmokeFace(car.position+Vector3.up*.9f);yield return new WaitForSeconds(.4f);bool facing=d.CanEnterCar;
    Require(!away&&facing,"Outside a chase, Enter vehicle needs the car in front of you (facing away "+away+", facing it "+facing+")");}
   // -- V30 round 27: a chapter run keeps the notes it has filed into its next night; a night restarted drops what was not filed
   {var s9=d.Story;s9.BeginChapter();s9.BeginNight(1);bool fresh=!s9.Knows("stairs");s9.Unlock("stairs",true);s9.CommitChapter();s9.BeginNight(2);bool kept=s9.Knows("stairs");
    s9.Unlock("photo",true);s9.Unlock("door",true);s9.BeginNight(2);bool dropped=!s9.Knows("door")||ServiceStory29.Text("door")==null;s9.Reload();
    Require(fresh&&kept&&dropped,"A chapter run carries the notes it filed into its next night (kept "+kept+") and a restarted night drops what was not filed ("+dropped+")");}
   // -- V30 round 27: the ignition crank stops when the route goes back to the title
   {d.BeginShift(0);d.PaperOpen=false;yield return null;d.Audio.Ignition(true);yield return null;bool on=d.Audio.IgnitionPlaying;d.Title();yield return null;yield return null;bool off=!d.Audio.IgnitionPlaying;
    Require(on&&off,"The ignition crank stops at the title (playing "+on+", stopped "+off+")");d.BeginShift(0);d.PaperOpen=false;yield return null;}
   {int loud=0;foreach(var tm in FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(tm.font&&!tm.font.dynamic&&(tm.fontSize!=0||tm.fontStyle!=FontStyle.Normal))loud++;
    Require(ServiceInstrumentText.Quieted>0&&loud==0,"World lettering in a baked font carries no ignored size override (it filled the log with warnings): "+ServiceInstrumentText.Quieted+" cleared, "+loud+" left");}
   {var mn=FindAnyObjectByType<ServiceMenus>();Require(mn&&mn.Warmups==1,"The menu pages are built once, unseen, at start (the first showing of the title froze a frame for 0.4-1.4 s)");}
   var st=d.Story;
   // -- V30 road pass: parked at a finished house, two taps on the roof; passing a served house the lights stutter, never too far
   {var am=FindAnyObjectByType<ServiceAmbience27>();ServiceAmbience27.RoofInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var hp=d.Property(3);d.Docket.Find(e=>e.Property==3).Result=ServiceResult.LeftAtDoor;
    var R0=hp.ApproachRoute!=null&&hp.ApproachRoute.Length>0?hp.ApproachRoute[0]:hp.Gate.position;d.Player.TeleportCar(R0+Vector3.up*.3f,Quaternion.LookRotation(FlatV(hp.Gate.forward)));d.Player.StopEngine();yield return Hushed(40f);int t0=am?am.RoofTaps:0;int pt0=am?am.RoofTapsPlayed:0;int bo0=d.Vehicle.Brownouts;
    yield return WaitFor(()=>am&&am.RoofTaps>t0,30f);yield return new WaitForSeconds(1.6f);bool tapped=am&&am.RoofTaps==t0+1&&am.RoofTapsPlayed==pt0+1&&d.Vehicle.Brownouts>bo0&&st.Knows("taps");ServiceAmbience27.RoofInTests=false;
    Require(tapped,"Parked at a finished house, two taps on the roof - Sofia's knock (and it goes in his notes) (taps "+(am?am.RoofTaps-t0:-1)+", played "+(am?am.RoofTapsPlayed-pt0:-1)+", door "+Vector3.Distance(d.Scene.Car.position,hp.Door.position).ToString("F0")+" m, notice \""+d.Notice+"\", busy "+d.Busy+", car "+d.Player.InCar+", hush "+d.Audio.Hush+")");
    bool fl=d.Storm.FlashesEnabled;d.Storm.FlashesEnabled=true;int b0=d.Vehicle.Brownouts;d.Vehicle.Brownout(.63f);float minK=1f;float tb=Time.time+.7f;while(Time.time<tb){minK=Mathf.Min(minK,d.Vehicle.BeamScale);yield return null;}yield return new WaitForSeconds(.3f);
    Require(d.Vehicle.Brownouts==b0+1&&minK>.05f&&minK<.5f&&d.Vehicle.BeamScale==1f&&ServiceDrivingHands.Dim==1f,"A brownout: the beams stutter, never below 10%, and come back full ("+minK.ToString("F2")+")");d.Storm.FlashesEnabled=fl;d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 road pass: near tonight's house the radio drifts; not on night one
   {ServiceVehiclePresentation.DriftInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var hp=d.Property(3);if(!d.Vehicle.RadioOn)d.Vehicle.ToggleRadio();
    System.Func<ServiceProperty,Vector3> R0=q=>q.ApproachRoute!=null&&q.ApproachRoute.Length>0?q.ApproachRoute[0]:q.Gate.position;d.Player.TeleportCar(R0(hp)+Vector3.up*.3f,Quaternion.LookRotation(FlatV(hp.Gate.forward)));yield return new WaitForSeconds(4f);float near=d.Vehicle.Drift;
    d.BeginShift(0);d.PaperOpen=false;yield return null;if(!d.Vehicle.RadioOn)d.Vehicle.ToggleRadio();d.Player.TeleportCar(R0(hp)+Vector3.up*.3f,Quaternion.LookRotation(FlatV(hp.Gate.forward)));yield return new WaitForSeconds(3f);float one=d.Vehicle.Drift;
    d.BeginShift(2);d.PaperOpen=false;yield return null;d.Vehicle.ResetRadio();d.Docket.Find(e=>e.Property==1).Result=ServiceResult.LeftAtDoor;var home=d.Property(2);int a0=d.Vehicle.AutoOns;
    d.Player.TeleportCar(R0(home)+Vector3.up*.3f,Quaternion.LookRotation(FlatV(home.Gate.forward)));yield return Hushed(40f);yield return WaitFor(()=>d.Vehicle.AutoOns>a0,12f);bool autoOn=d.Vehicle.AutoOns==a0+1&&d.Vehicle.RadioOn;
    d.Vehicle.ResetRadio();ServiceVehiclePresentation.DriftInTests=false;
    Require(near>.5f&&one==0f,"Near Harrow's on night two the radio drifts - the song sags, hiss and breath under it; not on night one ("+near.ToString("F2")+" / "+one.ToString("F2")+")");
    Require(autoOn,"Night three, after Mother's, near home the radio comes on by itself - once");d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 road pass: braking hard on the road on night two, something stands behind you - only in the mirror, only while the brake is held
   {ServiceOmens.BrakeInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var om=d.Omens;var pl=d.Player;yield return Hushed(45f);
    int rk=0;foreach(var e in d.Docket)if(rk++<2)e.Result=ServiceResult.LeftAtDoor;
    var rt=d.Scene.Route;int seg=-1;for(int i=1;i+2<rt.Length&&seg<0;i++){var a=rt[i].position;var b=rt[i+2].position;var m=rt[i+1].position;if(Vector3.Angle(FlatV(m-a),FlatV(b-m))>12f)continue;bool far=true;
     foreach(var p in d.Scene.Properties)if(p&&p.Mailbox&&(Vector3.Distance(p.Mailbox.position,m)<45f||Vector3.Distance(p.Mailbox.position,a)<30f||Vector3.Distance(p.Mailbox.position,b)<30f))far=false;if(d.Scene.Depot&&Vector3.Distance(d.Scene.Depot.position,m)<70f)far=false;if(far)seg=i;}
    Require(seg>0,"A straight stretch of road for the brake test");var A=rt[seg].position;var B=rt[seg+2].position;
    pl.TeleportCar(A+(B-A).normalized*2f+Vector3.up*.3f,Quaternion.LookRotation(FlatV(B-A)));yield return null;pl.StartEngine();yield return WaitFor(()=>pl.EngineRunning,5f);
    int f0=om.BrakeFigures;pl.SmokeSteering=0;pl.SmokeThrottle=1;yield return WaitFor(()=>pl.Speed>7.5f,8f);float top=pl.Speed;pl.SmokeThrottle=0;pl.SmokeBrake=true;
    yield return WaitFor(()=>pl.Speed<.3f,4f);yield return new WaitForSeconds(.5f);var ent=d.Scene.Entity;var car=d.Scene.Car;float lamp=d.Vehicle.BrakeLight;
    bool shown=om.BrakeFigures==f0+1&&ent&&ent.activeSelf&&om.BrakeShowing;var bd=ent.transform.position-car.position;bd.y=0;float back=bd.magnitude;
    var mv=d.Scene.View.WorldToViewportPoint(ent.transform.position+Vector3.up*1.2f);bool notMain=mv.z<0||mv.x<0||mv.x>1||mv.y<0||mv.y>1;
    Require(lamp>5f&&shown&&back>ServiceOmens.FarBack-1f&&back<ServiceOmens.FarBack+1.5f&&Vector3.Dot(car.forward,bd.normalized)<-.95f&&notMain,"Night two, braking hard on the road: the brake lights glow and something stands in the road behind you - only in the mirror (top "+top.ToString("F1")+", lamp "+lamp.ToString("F1")+", "+back.ToString("F1")+" m, shown "+shown+", main "+notMain+")");
    if(Environment.GetCommandLineArgs().Contains("-brakeProbe"))yield return BrakeProbe();
    var mc=d.Vehicle.MirrorCamera;var tex=d.Vehicle.MirrorTexture;var p0=ent.transform.position;var hv=mc.WorldToViewportPoint(p0+Vector3.up*1.6f);var fv=mc.WorldToViewportPoint(p0+Vector3.up*.25f);
    float cx=(hv.x+fv.x)*.5f,y0=Mathf.Clamp01(Mathf.Min(hv.y,fv.y)),y1=Mathf.Clamp01(Mathf.Max(hv.y,fv.y)),x0=Mathf.Clamp01(cx-.02f),x1=Mathf.Clamp01(cx+.02f);
    var rect=new Rect(x0*tex.width,y0*tex.height,Mathf.Max(2f,(x1-x0)*tex.width),Mathf.Max(2f,(y1-y0)*tex.height));
    yield return new WaitForEndOfFrame();var on=Grab(tex,rect);{var prev=RenderTexture.active;RenderTexture.active=tex;var shot=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);shot.Apply();RenderTexture.active=prev;File.WriteAllBytes(Path.Combine(dir,"v30-mirror-brake.png"),shot.EncodeToPNG());Destroy(shot);}
    ent.SetActive(false);yield return null;yield return new WaitForEndOfFrame();var off=Grab(tex,rect);ent.SetActive(true);
    float diff=0,red=0,green=0;int n=Mathf.Min(on.Length,off.Length),fig=0;for(int i=0;i<n;i++){float dd=(Mathf.Abs(on[i].r-off[i].r)+Mathf.Abs(on[i].g-off[i].g)+Mathf.Abs(on[i].b-off[i].b))/3f;diff+=dd;if(dd>.03f){fig++;red+=on[i].r;green+=on[i].g;}}diff/=Mathf.Max(1,n);red/=Mathf.Max(1,fig);green/=Mathf.Max(1,fig);
    Require(n>0&&diff>.02f&&fig>40&&red>.1f&&red>green*1.5f,"...and it is really there in the mirror, in the red of the brake lights (difference "+diff.ToString("F3")+", "+fig+" pixels of it, red "+red.ToString("F2")+" green "+green.ToString("F2")+")");
    {var gv=d.Scene.View.WorldToViewportPoint(d.Vehicle.MirrorPoint);
     Require(om.MirrorGlances>0&&gv.z>0&&gv.x>.3f&&gv.x<.7f&&gv.y>.3f&&gv.y<.75f,"...and stopped, your eyes go to the mirror (it sits at "+gv.x.ToString("F2")+", "+gv.y.ToString("F2")+" of the view)");}
    ServiceOmens.BrakeHold=7f;pl.SmokeBrake=false;yield return new WaitForSeconds(.35f);var ag=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();bool gone=!ent.activeSelf&&!om.BrakeShowing&&(!ag||ag.enabled)&&!om.Focusing;
    pl.SmokeBrake=true;yield return new WaitForSeconds(.4f);bool once=om.BrakeFigures==f0+1&&!ent.activeSelf;pl.SmokeBrake=false;
    Require(gone&&once,"Let off the brake and it is gone; brake again and the road is empty");
    d.BeginShift(0);d.PaperOpen=false;yield return null;pl.TeleportCar(A+(B-A).normalized*2f+Vector3.up*.3f,Quaternion.LookRotation(FlatV(B-A)));yield return null;pl.StartEngine();yield return WaitFor(()=>pl.EngineRunning,5f);
    pl.SmokeThrottle=1;yield return WaitFor(()=>pl.Speed>7.5f,8f);pl.SmokeThrottle=0;pl.SmokeBrake=true;yield return WaitFor(()=>pl.Speed<.3f,4f);yield return new WaitForSeconds(.3f);
    bool none=om.BrakeFigures==f0+1&&!ent.activeSelf&&d.Vehicle.BrakeLight>5f;pl.SmokeBrake=false;pl.SmokeThrottle=0;pl.StopEngine();ServiceOmens.BrakeInTests=false;
    Require(none,"Night one: the brake lights, and nothing behind you");
    // -- stopping with S (the reverse pedal) while it stands there: the car holds, lamps lit, eyes to the mirror; let go and it is gone, and S again reverses
    ServiceOmens.BrakeInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;{int rk2=0;foreach(var e in d.Docket)if(rk2++<2)e.Result=ServiceResult.LeftAtDoor;}
    pl.TeleportCar(A+(B-A).normalized*2f+Vector3.up*.3f,Quaternion.LookRotation(FlatV(B-A)));yield return null;pl.StartEngine();yield return WaitFor(()=>pl.EngineRunning,5f);
    int f1=om.BrakeFigures,g1=om.MirrorGlances;pl.SmokeThrottle=1;yield return WaitFor(()=>pl.Speed>7.5f,8f);pl.SmokeThrottle=-1;yield return WaitFor(()=>pl.Speed<.05f,4f);
    float tH=Time.time+1.5f,maxSp=0,minLamp=999f;while(Time.time<tH){maxSp=Mathf.Max(maxSp,pl.Speed);minLamp=Mathf.Min(minLamp,d.Vehicle.BrakeLight);yield return null;}
    bool heldS=om.BrakeFigures==f1+1&&om.BrakeShowing&&maxSp<.05f&&minLamp>5f&&om.MirrorGlances==g1+1;pl.SmokeThrottle=0;yield return new WaitForSeconds(.3f);bool goneS=!om.BrakeShowing&&!ent.activeSelf;
    pl.SmokeThrottle=-1;yield return new WaitForSeconds(1f);bool revS=pl.Speed>.5f;pl.SmokeThrottle=0;pl.SmokeBrake=true;yield return new WaitForSeconds(.5f);pl.SmokeBrake=false;pl.StopEngine();ServiceOmens.BrakeInTests=false;
    Require(heldS&&goneS&&revS,"Stopping with S while it stands there holds the car - lamps lit, eyes to the mirror; let go and it is gone, and S again reverses (figure "+(om.BrakeFigures-f1)+", speed "+maxSp.ToString("F2")+", lamp "+minLamp.ToString("F0")+", gone "+goneS+", reverses "+revS+")");
    d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 road pass: get away in the car and it stands where it stopped and watches you; get out to look and it is gone
   {ServiceHorror.LingerInTests=true;d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1,4})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(5);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);d.Horror.Begin(5);yield return new WaitForSeconds(1.5f);
    yield return Sprint(p.Door.position+o*1.8f,true,30,()=>d.Horror.Caught);yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);
    bool atCar=!d.Horror.Caught&&d.CanEnterCar;int l0=d.Horror.Lingers;if(atCar){d.Player.EnterCar();yield return null;}var ent=d.Scene.Entity;var car=d.Scene.Car;
    System.Func<float> Gap=()=>{var lg=ent.transform.position-car.position;lg.y=0;return lg.magnitude;};float from=Gap();bool lingers=atCar&&d.Horror.Phase==PursuitPhase.Escaped&&d.Horror.Lingering&&ent.activeSelf&&d.Horror.Lingers==l0+1;
    yield return WaitFor(()=>d.Horror.LingerStanding||!d.Horror.Lingering,14f);float lgap=Gap();bool stands=d.Horror.LingerStanding&&ent.activeSelf;var stood=ent.transform.position;
    {float u=Time.time+1.2f;while(Time.time<u){d.Player.FocusOn(ent.transform.position+Vector3.up*1.2f,1f);yield return null;}}var lv=d.Scene.View.WorldToViewportPoint(ent.transform.position+Vector3.up*1.2f);yield return Shot("v30-linger-in-the-lights");
    yield return new WaitForSeconds(2f);bool safe=!d.Horror.Caught&&d.Horror.Phase==PursuitPhase.Escaped&&ent.activeSelf&&d.Horror.Lingering&&Vector3.Distance(stood,ent.transform.position)<.3f;
    Require(lingers&&stands&&safe&&lgap>5f&&lgap<=ServiceHorror.LingerStand+.8f,"Get away in the car and it does not vanish - it comes on after you, stops a few metres off and stands there watching; it cannot get in (from "+from.ToString("F1")+" m to "+lgap.ToString("F1")+" m, lingers "+lingers+", stands "+stands+", safe "+safe+", ahead "+Vector3.Dot(car.forward,(ent.transform.position-car.position).normalized).ToString("F2")+", in view "+lv.x.ToString("F2")+" "+lv.y.ToString("F2")+")");
    if(!d.Player.TryExitCar())d.Player.SmokePlaceWalker(d.Scene.Car.position-d.Scene.Car.right*2.2f);yield return null;yield return null;bool gone=!d.Player.InCar&&!ent.activeSelf&&!d.Horror.Lingering;
    ServiceHorror.LingerInTests=false;Require(gone,"...and get out to look, and it is gone");d.Horror.ResetEncounter();d.BeginShift(0);d.PaperOpen=false;}
   // -- V30: night one, the drive home: the figure at the treeline, shown by a stroke of lightning, gone before you are level with it
   {d.BeginShift(0);d.PaperOpen=false;yield return null;foreach(var e in d.Docket)e.Result=ServiceResult.Served;bool fl=d.Storm.FlashesEnabled;d.Storm.FlashesEnabled=true;var om=d.Omens;var pl=d.Player;var ent=d.Scene.Entity;
    var rt=d.Scene.Route;int i0=Mathf.Min(16,rt.Length-1);var a=rt[i0].position;var b=rt[i0-2].position;pl.TeleportCar(a+Vector3.up*.3f,Quaternion.LookRotation(FlatV(b-a)));yield return null;pl.StartEngine();yield return WaitFor(()=>pl.EngineRunning,5f);
    int f0=om.GlimpseFlashes,l0=d.Storm.LightningCount,fired0=om.Fired;pl.SmokeSteering=0;pl.SmokeThrottle=1;yield return WaitFor(()=>om.Fired>fired0,8f);bool shown=ent.activeSelf&&om.Fired==fired0+1;
    var tv=d.Scene.View.WorldToViewportPoint(ent.transform.position+Vector3.up*1.2f);float ahead=Vector3.Distance(FlatV(ent.transform.position),FlatV(d.Scene.Car.position));float sp0=pl.Speed;int sl0=pl.Slams,sc0=d.Audio.Screeches;yield return new WaitForSeconds(.6f);float spAt=pl.Speed,fovAt=d.Scene.View.fieldOfView;bool slammed=pl.Slams==sl0+1&&d.Audio.Screeches==sc0+1&&spAt<1f&&fovAt<52f;
    bool flashed=om.GlimpseFlashes==f0+1&&d.Storm.LightningCount>l0;pl.SmokeThrottle=0;pl.SmokeBrake=true;yield return new WaitForSeconds(2.4f);pl.SmokeBrake=false;bool gone=!ent.activeSelf;var ag=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();bool unzoomed=d.Scene.View.fieldOfView>62f;
    pl.StopEngine();d.Storm.FlashesEnabled=fl;
    Require(shown&&flashed&&gone&&slammed&&unzoomed&&(!ag||ag.enabled)&&tv.z>0&&tv.x>.03f&&tv.x<.97f&&ahead>18f&&ahead<28f,"Night one, the drive home: a figure at the treeline - lightning shows it standing there - and it is gone before you are level with it (shown "+shown+", "+ahead.ToString("F0")+" m ahead at "+tv.x.ToString("F2")+" of the view, lightning "+flashed+", gone "+gone+"; the car stopped dead "+slammed+" from "+sp0.ToString("F1")+" to "+spAt.ToString("F1")+" m/s with a screech, zoomed to "+fovAt.ToString("F0")+" and back out "+unzoomed+")");
    d.BeginShift(0);d.PaperOpen=false;}
   // -- V30: running, the torch beam drops to the ground ahead (a level beam lit nothing on an open drive); standing, it is level again
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);var A=p.ApproachRoute;Require(A!=null&&A.Length>6,"Morrow's drive has a walked line");int k=A.Length/2;
    d.Player.SmokePlaceWalker(A[k]);yield return new WaitForSeconds(.4f);var torch=d.Scene.Flashlight;var view=d.Scene.View.transform;if(torch&&!torch.enabled)d.ToggleTorch();
    System.Func<float> Dip=()=>(Mathf.Asin(Mathf.Clamp(view.forward.y,-1f,1f))-Mathf.Asin(Mathf.Clamp(torch.transform.forward.y,-1f,1f)))*Mathf.Rad2Deg;
    d.Player.SmokeFace(A[k-3]);yield return new WaitForSeconds(.3f);float rest=Dip();d.Player.SmokeWalk=Vector2.up;d.Player.SmokeSprint=true;float maxDip=-99,minDip=99;float tr=Time.time+1.6f;
    while(Time.time<tr){d.Player.SmokeFace(A[Mathf.Max(0,k-3)]);if(Time.time>tr-.7f){maxDip=Mathf.Max(maxDip,Dip());minDip=Mathf.Min(minDip,Dip());}yield return null;}
    float runI=torch.intensity;bool on=torch.enabled;d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;yield return new WaitForSeconds(1.2f);float after=Dip();
    Require(on&&minDip>rest+ServiceHands.RunDip-5f&&maxDip<rest+ServiceHands.RunDip+5f&&maxDip-minDip>.8f&&Mathf.Abs(after-rest)<1.5f&&runI>ServiceTorchExposure.Throw*1.6f,"Running, the torch beam drops to the ground ahead and bounces with the stride; standing, it is level again (rest "+rest.ToString("F1")+", running "+minDip.ToString("F1")+".."+maxDip.ToString("F1")+", after "+after.ToString("F1")+" deg below the view; torch "+runI.ToString("F0")+")");
    d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 round 26: out of breath and walking (the chase tour went black when the runner was winded), the beam stays on the ground ahead
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);var A=p.ApproachRoute;int k=A.Length-2;d.Player.SmokePlaceWalker(A[k]);yield return new WaitForSeconds(.4f);var torch=d.Scene.Flashlight;var view=d.Scene.View.transform;if(torch&&!torch.enabled)d.ToggleTorch();
    System.Func<float> Dip=()=>(Mathf.Asin(Mathf.Clamp(view.forward.y,-1f,1f))-Mathf.Asin(Mathf.Clamp(torch.transform.forward.y,-1f,1f)))*Mathf.Rad2Deg;
    d.Player.SmokeFace(A[0]);yield return new WaitForSeconds(.3f);float rest=Dip();d.Player.SmokeWalk=Vector2.up;d.Player.SmokeSprint=true;float tw=Time.time+9f;while(Time.time<tw&&!d.Player.Winded){d.Player.SmokeFace(A[0]);yield return null;}
    bool winded=d.Player.Winded;d.Player.SmokeSprint=false;float minDip=99,spd=99,runI=0;float tr=Time.time+.8f;while(Time.time<tr){d.Player.SmokeFace(A[0]);if(Time.time>tr-.45f){minDip=Mathf.Min(minDip,Dip());spd=Mathf.Min(spd,d.Player.HorizontalSpeed);runI=torch.intensity;}yield return null;}
    bool stillWinded=d.Player.Winded;d.Player.SmokeWalk=Vector2.zero;
    Require(winded&&stillWinded&&spd>1.4f&&spd<3.5f&&minDip>rest+ServiceHands.RunDip-5f&&runI>ServiceTorchExposure.Throw*1.4f,"Out of breath and walking, the torch beam stays on the ground ahead (rest "+rest.ToString("F1")+", "+minDip.ToString("F1")+" deg below the view at "+spd.ToString("F1")+" m/s, winded "+stillWinded+", torch "+runI.ToString("F0")+")");
    d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 round 24: in a chase the torch falters when it is a few steps behind you, holds steady when it is further back, and steadies when the chase ends
   {bool fl=d.Storm.FlashesEnabled;d.Storm.FlashesEnabled=true;ServiceDread.StutterInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.5f);
    var tp=p.TableApproach.position;d.Player.SmokePlaceWalker(tp);yield return new WaitForSeconds(.3f);d.Player.SmokeFace(tp+(tp-p.Door.position));yield return new WaitForSeconds(.3f);var torch=d.Scene.Flashlight;if(torch&&!torch.enabled)d.ToggleTorch();d.Horror.Begin(5);yield return WaitFor(()=>d.Horror.Phase==PursuitPhase.Chase,7f);
    bool chased=d.Horror.Phase==PursuitPhase.Chase;var view=d.Scene.View.transform;var ag=d.Horror.Agent;var te=d.TorchExposure;
    System.Func<float> Light=()=>torch&&torch.enabled&&te&&te.Scale>.001f?torch.intensity/(ServiceTorchExposure.Throw*te.Scale):1f; /* standing indoors: no run boost, no scene flicker */
    System.Func<float,bool> Hold=m=>{if(!ag)return false;var f=FlatV(view.forward).normalized;var r=new Vector3(f.z,0,-f.x);float tol=Mathf.Min(1.6f,m*.35f);foreach(var dir in new[]{-f,(-f+r).normalized,(-f-r).normalized,r,-r}){if(UnityEngine.AI.NavMesh.SamplePosition(view.position+dir*m,out var hit,2.5f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(FlatV(hit.position-view.position).magnitude-m)<tol){ag.Warp(hit.position);return true;}}return false;};bool everCaught=false;
    int s0=d.Dread.TorchStutters;float minNear=1f,tn=Time.time+6f;
    while(Time.time<tn&&d.Horror.Active&&!d.Horror.Caught){Hold(3.4f);minNear=Mathf.Min(minNear,Light());yield return null;}everCaught|=d.Horror.Caught;
    int near=d.Dread.TorchStutters-s0;int s1=-1;float minOut=1f,outAt=0,to=Time.time+3f;
    while(Time.time<to&&d.Horror.Active&&!d.Horror.Caught){if(!Hold(8.5f)&&ag&&UnityEngine.AI.NavMesh.SamplePosition(p.Gate.position,out var gh,4f,UnityEngine.AI.NavMesh.AllAreas))ag.Warp(gh.position);if(Time.time>to-2.2f){if(s1<0){s1=d.Dread.TorchStutters;outAt=ag?Vector3.Distance(ag.transform.position,view.position):0;}minOut=Mathf.Min(minOut,Light());}yield return null;}everCaught|=d.Horror.Caught;
    int outN=s1<0?-1:d.Dread.TorchStutters-s1;
    {float tw=Time.time+5f;while(Time.time<tw&&d.Horror.Active&&!d.Horror.Caught&&ServiceTorchExposure.Stutter>=1f){Hold(3.4f);yield return null;}}
    bool caught=everCaught||d.Horror.Caught;bool dipping=ServiceTorchExposure.Stutter<1f;d.Horror.ResetEncounter();float t1=Time.time,lastDip=0;while(Time.time<t1+1.2f){if(ServiceTorchExposure.Stutter<1f)lastDip=Time.time-t1;yield return null;}float endLight=Light();
    Require(chased&&!caught&&near>=1&&minNear<.4f&&outN==0&&minOut>.99f&&outAt>6.5f&&dipping&&lastDip<.7f&&endLight>.99f,"In a chase the torch falters when it is a few steps behind you, holds steady when it is further back, and steadies when the chase ends (caught "+caught+", "+near+" falters at 3.4 m, light down to "+minNear.ToString("F2")+"; "+outN+" at "+outAt.ToString("F1")+" m, lowest "+minOut.ToString("F2")+"; ended mid-falter "+dipping+", last dip "+lastDip.ToString("F2")+" s after, light "+endLight.ToString("F2")+")");
    d.Storm.FlashesEnabled=fl;ServiceDread.StutterInTests=false;d.BeginShift(0);d.PaperOpen=false;}
   // -- V30 round 24: with the watcher at your back your hand shakes as your nerve goes - the torch light trembles - and steadies with it
   {d.BeginShift(1);d.PaperOpen=false;var w3=d.Property(3);d.Player.SmokePlaceWalker(w3.TableApproach.position);yield return null;var torch=d.Scene.Flashlight;if(torch&&!torch.enabled)d.ToggleTorch();d.Horror.Begin(3);yield return null;
    var view=d.Scene.View.transform;var away=view.position-(d.Horror.Agent.transform.position-view.position);yield return Face(away);
    float tw=Time.time+12f;while(Time.time<tw&&!d.Horror.Caught&&d.Horror.Fear<.7f)yield return null;
    float fear=d.Horror.Fear,shake=d.Dread.HandShake;float x0=99,x1=-99,y0=99,y1=-99;float ts=Time.time+.45f;
    while(Time.time<ts&&!d.Horror.Caught){var lf=view.InverseTransformDirection(torch.transform.forward);x0=Mathf.Min(x0,lf.x);x1=Mathf.Max(x1,lf.x);y0=Mathf.Min(y0,lf.y);y1=Mathf.Max(y1,lf.y);yield return null;}
    float spread=Mathf.Max(x1-x0,y1-y0)*Mathf.Rad2Deg;bool caught=d.Horror.Caught;
    {float tc=Time.time+2.6f;while(Time.time<tc&&!d.Horror.Caught){d.Horror.SteadyNerve();yield return new WaitForSeconds(.12f);}}
    float calmShake=d.Dread.HandShake;x0=99;x1=-99;y0=99;y1=-99;ts=Time.time+.45f;while(Time.time<ts&&!d.Horror.Caught){d.Horror.SteadyNerve();var lf=view.InverseTransformDirection(torch.transform.forward);x0=Mathf.Min(x0,lf.x);x1=Mathf.Max(x1,lf.x);y0=Mathf.Min(y0,lf.y);y1=Mathf.Max(y1,lf.y);yield return null;}
    float calmSpread=Mathf.Max(x1-x0,y1-y0)*Mathf.Rad2Deg;d.Horror.ResetEncounter();yield return null;
    Require(!caught&&fear>=.7f&&shake>.6f&&spread>.35f&&calmShake<.2f&&calmSpread<.2f,"With the watcher at your back your hand shakes as your nerve goes and steadies with it (fear "+fear.ToString("F2")+": shaking "+shake.ToString("F2")+", the beam moves "+spread.ToString("F2")+" deg; steadied: "+calmShake.ToString("F2")+", "+calmSpread.ToString("F2")+" deg)");
    d.BeginShift(0);d.PaperOpen=false;}
  }
  IEnumerator V29(){
   var st=d.Story;Require(st!=null,"V29: the story notes are installed");
   // -- notes: a new route starts with only the route and Sofia; a paper read goes in (and the 'notes updated' line shows)
   {st.ResetRoute();d.BeginShift(0);d.PaperOpen=false;yield return null;bool fresh=st.Knows("route")&&st.Knows("sofia")&&st.Known.Count==2;
    bool added=st.Unlock("photo");bool toast=st.Toast;bool again=!st.Unlock("photo");yield return null;yield return null;bool carLabel=d.Player.InCar&&HudText(ServiceScript.NotesUpdated);
    d.PaperOpen=true;yield return null;yield return null;int shown=d.HUD?d.HUD.NotesShown:-1;yield return Shot("v29-notes-clipboard");d.PaperOpen=false;
    Require(carLabel,"In the car the notes line reads NOTES UPDATED  ·  TAB");
    Require(fresh&&added&&toast&&again&&shown==3,"Notes: a new route knows only the route and Sofia; a paper read goes in once, the 'notes updated' line shows, and the clipboard shows all three (shown "+shown+")");}
   // -- a later night starts knowing what the earlier nights' recaps said (a continued route or a chapter)
   {st.ResetRoute();d.BeginShift(2);d.PaperOpen=false;yield return null;var need=new[]{"route","sofia","photo","taps","cellar","devil","gate","people","june","home"};var miss=need.Where(k=>!st.Knows(k)).ToArray();
    Require(miss.Length==0,"Notes: night three starts knowing nights one and two ("+(miss.Length==0?"all there":"missing "+string.Join(",",miss))+")");}
   // -- the depot recap after night one (typed on black) puts its facts in the notes
   {st.ResetRoute();d.BeginShift(0);d.PaperOpen=false;foreach(var entry in d.Docket)entry.Result=ServiceResult.Served;d.Player.TeleportCar(new Vector3(-10,.08f,0),Quaternion.identity);d.Player.EnterCar();d.Player.StopEngine();yield return null;
    ServiceTimecard.RecapInTests=true;var tc=d.Timecard;int r0=tc.Recaps;bool filed=d.TryFinishShift();yield return new WaitForSeconds(4f);yield return Shot("v29-recap");bool hidden=!ReportButton();
    yield return WaitFor(()=>!tc.CardUp,60f);ServiceTimecard.RecapInTests=false;yield return null;yield return null;bool after=ReportButton();
    Require(filed&&tc.Recaps==r0+1&&tc.LastRecap.Contains("scratched out")&&tc.LastRecap.Contains("a girl at the desk")&&st.Knows("photo")&&st.Knows("taps")&&!tc.CardUp,"Night one ends with the recap at the depot - the photo, the girl at the desk and the two taps - and they go in his notes ("+tc.LastRecap.Substring(0,Mathf.Min(60,tc.LastRecap.Length))+")");
    Require(hidden&&after,"The report's Continue button is not under the depot recap (Enter or a click skipped it) and comes once it is done (under "+!hidden+", after "+after+")");d.BeginShift(0);d.PaperOpen=false;}
   // -- ...and after night two: the whole of 1958, said outright
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;yield return null;ServiceTimecard.RecapInTests=true;var tc=d.Timecard;int r0=tc.Recaps;tc.NightEnd();yield return WaitFor(()=>!tc.CardUp,70f);ServiceTimecard.RecapInTests=false;
    Require(tc.Recaps==r0+1&&tc.LastRecap.Contains("Old Mrs. Vale shut the door")&&tc.LastRecap.Contains("Devil's child")&&st.Knows("cellar")&&st.Knows("gate")&&st.Knows("people"),"Night two ends with the recap: the cellar, who did what, the Devil's child - and his notes have it");}
   // -- the night-one hints (Tab, V, B) are timed from when you have control, not from when the shift (and the intro) began
   {d.BeginShift(0);d.PaperOpen=false;yield return new WaitForSeconds(.6f);float c0=d.ControlTime;var tc=d.Timecard;tc.Card("x","y",1.6f,true,null);yield return new WaitForSeconds(.4f);float c1=d.ControlTime;yield return new WaitForSeconds(1f);float c2=d.ControlTime;yield return WaitFor(()=>!tc.CardUp,8f);yield return new WaitForSeconds(.5f);float c3=d.ControlTime;
    d.PaperOpen=true;yield return null;float c4=d.ControlTime;yield return new WaitForSeconds(1f);float c5=d.ControlTime;d.PaperOpen=false;
    Require(c0>.3f&&Mathf.Abs(c2-c1)<.05f&&c3>c2+.2f&&c3<28f&&Mathf.Abs(c5-c4)<.05f,"Night one: the hints' clock runs only while you have control and can see them (before "+c0.ToString("F1")+", under a card "+c1.ToString("F2")+"->"+c2.ToString("F2")+", after "+c3.ToString("F1")+", clipboard up "+c4.ToString("F2")+"->"+c5.ToString("F2")+")");}
   // -- Harrow's sermon notes, night two: your eyes go to them as you come to his table, and reading them goes in the notes
   {st.ResetRoute();ServiceScenes27.GlanceInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(3);int g0=d.Scenes.Glances;
    var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 harrow-sermon");bool shown=t&&t.gameObject.activeInHierarchy;
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return WaitFor(()=>d.Scenes.Glances>g0,5f);bool first=d.Scenes.Glances>g0&&d.Busy;
    d.BeginShift(1);d.PaperOpen=false;yield return null;int g1=d.Scenes.Glances;d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return WaitFor(()=>d.Scenes.Glances>g1,5f); // V29 (review): restarted mid-glance
    d.Player.SmokeMouse=new Vector2(30,0); // and the mouse pulls hard to one side the whole time
    bool glanced=first&&d.Scenes.Glances>g1&&d.Scenes.LastGlance=="harrow-sermon";bool locked=d.Focusing;yield return WaitFor(()=>!d.Busy,4f);var gv=d.Scene.View.transform;float gAngle=Vector3.Angle(gv.forward,d.Scenes.LastGlanceAt-gv.position);
    yield return new WaitForSeconds(.3f);float gAfter=Vector3.Angle(gv.forward,d.Scenes.LastGlanceAt-gv.position);d.Player.SmokeMouse=Vector2.zero;
    Require(locked&&gAngle<12f&&!d.Focusing&&gAfter>gAngle+15f,"The glance turns your eyes onto the paper, a mouse pulling away is held off while it lasts, and the mouse is yours again after ("+gAngle.ToString("F1")+" deg off at the end, "+gAfter.ToString("F0")+" deg once the mouse is free)");
    bool read=false;if(t){for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(t.position);yield return null;}if(d.Scenes.CanReadPage){d.Scenes.ReadPage();yield return new WaitForSeconds(.4f);read=d.Scenes.PageOpen&&d.Scenes.LastReadable=="harrow-sermon";yield return Shot("v29-sermon");d.Scenes.SmokeClosePage();}}
    ServiceScenes27.GlanceInTests=false;
    Require(shown&&glanced&&read&&st.Knows("five")&&st.Knows("devil"),"Harrow's, night two: his sermon notes on the table - your eyes go to them (again after the night is restarted mid-glance), you read them, and the five families and the Devil's child go in the notes (shown "+shown+", glance "+glanced+", read "+read+")");
    Require(ServiceScript.ReadHarrowSermon.Contains("Devil's child")&&ServiceScript.ReadHarrowSermon.Contains("cellar"),"The sermon itself says what the notes take from it: the Devil's child, the cellar");}
   // -- reading a page: the note goes in at once, the notes line comes when the page is put down
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 morrow-bulletin");bool got=false,under=true,after=false;
    if(t){Vector3 stand=t.position;float best=99;for(int a=0;a<24;a++){var dv=Quaternion.Euler(0,a*15,0)*Vector3.forward;var q=t.position+dv*1.25f;if(UnityEngine.AI.NavMesh.SamplePosition(q,out var h,.7f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(h.position.y-t.position.y)<1.9f&&ServiceInteraction.Clear(h.position+Vector3.up*1.6f,t.position,t.parent,d.Scene.Walker.transform)){float dd=Vector3.Distance(h.position,q);if(dd<best){best=dd;stand=h.position;}}}
     d.Player.SmokePlaceWalker(stand);yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(t.position);yield return null;}
     if(d.Scenes.CanReadPage){d.Scenes.ReadPage();yield return null;got=st.Knows("floor");under=st.Toast;yield return new WaitForSeconds(5f);d.Scenes.PutDown();yield return null;after=st.Toast;}}
    Require(got&&!under&&after,"Reading a page puts its note in at once, and NOTES UPDATED comes when the page is put down, not unseen under it (in "+got+", under "+under+", after "+after+")");}
   // -- standing right over a paper (the table's end), the glance still ends on it - the look can tilt as far down as the mouse
   {st.ResetRoute();ServiceScenes27.GlanceInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 harrow-sermon");float ang=-1;int g0=d.Scenes.Glances;bool onScreen=false;
    if(t){Vector3 stand=t.position;float best=99;for(int a=0;a<24;a++){var dv=Quaternion.Euler(0,a*15,0)*Vector3.forward;var q=t.position+dv*.6f;if(UnityEngine.AI.NavMesh.SamplePosition(q,out var h,.6f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(h.position.y-t.position.y)<1.9f&&ServiceInteraction.Clear(h.position+Vector3.up*1.6f,t.position,t.parent,d.Scene.Walker.transform)){float dd=Vector3.Distance(h.position,q);if(dd<best){best=dd;stand=h.position;}}}
     d.Player.SmokePlaceWalker(stand);d.Player.SmokeLook(0,-10);yield return WaitFor(()=>d.Scenes.Glances>g0,5f);yield return WaitFor(()=>!d.Busy,6f);var v=d.Scene.View.transform;ang=Vector3.Angle(v.forward,t.position-v.position);var vp=d.Scene.View.WorldToViewportPoint(t.position);onScreen=vp.z>0&&vp.x>.12f&&vp.x<.88f&&vp.y>.06f&&vp.y<.94f;yield return Shot("v29-glance-close");}
    ServiceScenes27.GlanceInTests=false;Require(onScreen,"Standing at Harrow's table right by his sermon, the glance still ends with the paper in plain view ("+ang.ToString("F1")+" deg from the centre)");}
   // -- the sermon lies beside where the papers go: aimed at it you are offered a read; aimed at the place for the papers,
   //    the notice (with R named whenever the page is in your aim too)
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(3);var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 harrow-sermon");bool read=false,desk=false;string got="";
    if(t){d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(t.position);yield return null;}yield return null;yield return null;read=HudHas("Read his notes");
     yield return Face(p.DeliveryPoint.position);yield return null;yield return null;desk=d.NearbyDoor()==3&&HudHas("Leave the notice");got=UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).Where(x=>x.gameObject.activeInHierarchy&&x.text.Contains("Leave the notice")).Select(x=>x.text).FirstOrDefault()??"";yield return Shot("v29-sermon-prompt");}
    Require(read&&desk,"Harrow's, night two: aimed at his sermon you are offered a read; aimed at the place for the papers you are offered the notice ('"+got+"')");}
   // -- V30: while the watcher comes down Harrow's hall (the build-up) his sermon cannot be opened - it started under the page
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(3);var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 harrow-sermon");bool during=false,noRead=false,began=false;
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);yield return Leave26(p);
    yield return WaitFor(()=>d.Scenes.BuildingUp,4f);during=d.Scenes.BuildingUp;if(t){yield return Face(t.position);yield return null;noRead=!d.Scenes.CanReadPage;}
    yield return WaitFor(()=>d.Horror.Active,10f);began=d.Horror.Active&&!d.Scenes.PageOpen;d.Horror.ResetEncounter();
    Require(during&&noRead&&began,"Harrow's, night two: while it comes down the hall his sermon cannot be opened, and the watcher never starts under a page (build-up "+during+", no read "+noRead+", began clear "+began+")");}
   // -- and the sermon is not there on night one
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable \u2014 harrow-sermon");
    Require(t&&!t.gameObject.activeInHierarchy,"Harrow's sermon notes are only there on night two");}
   // -- who it was: get away from Morrow's and he says it was Agnes Morrow (and it goes in the notes)
   // -- ...but only once he knows enough to: nothing on night one at Vale's, nothing before the page that says it; Walter is only what his door showed
   {st.ResetRoute();d.BeginShift(0);d.PaperOpen=false;yield return null;int i0=st.Identities;st.Survived(1);bool v1=st.Identities==i0;d.BeginShift(1);d.PaperOpen=false;yield return null;
    st.Survived(5);st.Survived(3);st.Survived(4);bool none=st.Identities==i0;st.Unlock("stairs",true);st.Survived(4);bool bell=st.Identities==i0+1&&st.LastIdentity==ServiceScript.Identity29[4];
    st.Survived(0);bool walter=st.Identities==i0+2&&st.LastIdentity==ServiceScript.Identity29[0]&&!st.Knows("gate")&&!ServiceScript.Identity29[0].Contains("'58")&&!ServiceScript.Identity29[0].Contains("girl");
    d.BeginShift(1);d.PaperOpen=false;bool heard=false;float hw=Time.time+10f;while(Time.time<hw){if(d.Notice==ServiceScript.Identity29[0]||d.Notice==ServiceScript.Identity29[4])heard=true;yield return null;}bool cut=!heard; // restarting the night drops a line still waiting
    st.MusicBox(d.Scene.Walker.transform.position,6f,.2f);bool box=st.MusicBoxPlaying;d.BeginShift(1);d.PaperOpen=false;yield return null;bool boxStopped=!st.MusicBoxPlaying;
    Require(v1&&none&&bell&&walter&&cut&&box&&boxStopped,"Who it was is said only once he knows enough to: not on night one at Vale's, not before the page or the recap that says it; Walter's only says what his door showed; a restarted night drops a waiting line and stops the music box (v1 "+v1+", none "+none+", bell "+bell+", walter "+walter+", cut "+cut+", box "+box+"/"+boxStopped+")");}
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;st.Unlock("floor",true);yield return null;var p=d.Property(5);d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    int id0=st.Identities;d.Life.OpenDoor(p,true);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);d.Horror.Begin(5);yield return WaitFor(()=>d.Horror.Active,3f);yield return new WaitForSeconds(.5f);
    d.Player.EnterCar();yield return null;bool escaped=d.Horror.Phase==PursuitPhase.Escaped;yield return WaitFor(()=>d.Notice==ServiceScript.Identity29[5],18f);bool said=d.Notice==ServiceScript.Identity29[5];
    Require(escaped&&st.Identities==id0+1&&said&&st.Knows("people"),"Who it was: away from Morrow's (her bulletin read), he says it was Agnes Morrow, her floor still wet - and the notes have it (escaped "+escaped+", said "+said+")");d.Horror.ResetEncounter();}
   // -- night three at Vale's: it comes out of the shut room upstairs - a straight run out gets away, waiting to look gets you caught
   foreach(int late in new[]{0,1,2}){bool hesitate=late==2;ServiceScenes27.RulesInTests=true;d.BeginShift(2);d.PaperOpen=false;if(d.Scene.LateRoad)d.Scene.LateRoad.SetActive(true);yield return null;var p=d.Property(1);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);yield return Leave26(p);bool doorWasOpen=d.Life.DoorOpenDegrees(1)>=25f;
    yield return WaitFor(()=>d.Horror.Active,8f);bool shut=d.Horror.FromShutRoom;float path=d.Horror.SpawnPathDistance;bool roomLine=d.Horror.Instruction==ServiceScript.ValeShutRoom;bool quietDoor=d.Horror.QuietFrontDoor||!d.Life.DoorClosing(1)&&doorWasOpen; yield return Shot("v29-vale3-"+late); // the creak only happens if her door was shut
    if(late>=1)yield return WaitFor(()=>d.Horror.Phase==PursuitPhase.Chase,4f);if(late==2)yield return new WaitForSeconds(1.6f);
    float t0=Time.time;yield return Sprint(p.Door.position+o*1.8f,true,30,()=>d.Horror.Caught);yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);
    float gap=d.Horror.Agent?Vector3.Distance(d.Horror.Agent.transform.position,d.Scene.Walker.transform.position):-1;bool atCar=!d.Horror.Caught&&d.CanEnterCar;if(atCar){d.Player.EnterCar();yield return null;}
    if(late==1)Require(shut,"Vale's, night three, measured: start running only once it moves - "+(atCar?"you just get away, it "+gap.ToString("F1")+" m behind":"it has you ("+gap.ToString("F1")+" m)"));
    if(late==0)Require(roomLine&&quietDoor,"Vale's, night three: \"Mother's room\" is the line on screen as it comes, and her front door only creaks open (line "+roomLine+", quiet door "+quietDoor+")");
    if(late==0){bool room=st.LastIdentity==ServiceScript.Identity29ValeRoom;Require(room,"Away from Vale's on night three, he says who it was: old Mrs. Vale, kept shut in that room ("+st.LastIdentity.Substring(0,Mathf.Min(40,st.LastIdentity.Length))+")");}
    if(late==1){}else if(!hesitate)Require(shut&&atCar&&d.Horror.Phase==PursuitPhase.Escaped,"Vale's, night three: it comes out of the shut room upstairs ("+path.ToString("F1")+" m behind you by the stairs) - out and down her drive at a run, you get away ("+(Time.time-t0).ToString("F1")+" s, it "+gap.ToString("F1")+" m behind)");
    else Require(shut&&!atCar&&(d.Horror.Caught||d.Horror.Phase==PursuitPhase.Attack),"Vale's, night three: stand and look for a second and a half once it moves, and it has you before the car (caught "+d.Horror.Caught+", "+gap.ToString("F1")+" m)");
    yield return WaitFor(()=>!d.Horror.Caught,8f);d.Horror.ResetEncounter();ServiceScenes27.RulesInTests=false;}
   // -- night three, the last house: June by the bed, your eyes turned to her, and he says who she is
   {st.ResetRoute();ServiceBlink.QuietInTests=false;d.BeginShift(2);d.PaperOpen=false;yield return null;var p=d.Property(2);var b=d.Blink;int r0=b.Route9Shows;int mb0=st.MusicBoxes;
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*1.6f);yield return new WaitForSeconds(.3f);yield return FaceAt(p.InteriorBounds.center+Vector3.up*1.4f,.4f);
    yield return WaitFor(()=>b.Route9Shows>r0,8f);bool held=d.Busy;bool hers=st.MusicBoxPlaying&&st.MusicBoxes>mb0;d.Player.SmokeMouse=new Vector2(30,0);yield return WaitFor(()=>d.Notice==ServiceScript.Route9June,6f);var jv=d.Scene.View.transform;float jAngle=Vector3.Angle(jv.forward,b.FocusPoint-jv.position);bool jLock=d.Focusing;bool jSeen=b.InFullView(jv.position,b.Route9At);
    Require(jSeen,"June stands in the open when he names her: head, waist and both sides in plain view (not behind a wall's edge)");
    d.Player.SmokeMouse=Vector2.zero;Require(jAngle<10f&&jLock&&hers,"June: when he says her name your eyes are on her face though the mouse pulls away, and her music box plays from her first moment ("+jAngle.ToString("F1")+" deg off)");yield return new WaitForSeconds(.2f);yield return Shot("v29-route9-june");bool fig=b.FigureShown;yield return WaitFor(()=>d.Notice==ServiceScript.Route9June,4f);bool said=d.Notice==ServiceScript.Route9June;yield return WaitFor(()=>!b.Running,8f);
    Require(held&&!d.Busy,"June holds you from her first moment (the papers cannot go down under her) and lets go after");
    Require(b.Route9Shows==r0+1&&fig&&said&&st.Knows("face")&&st.MusicBoxes>0&&!b.FigureShown,"Night three, 1 County Route 9: June by the bed - your eyes turned to her, her music box, and he says it isn't Sofia, it's June (shown "+(b.Route9Shows-r0)+", figure "+fig+", said "+said+")");}
   {st.ResetRoute();ServiceBlink.QuietInTests=false;d.BeginShift(2);d.PaperOpen=false;yield return null;var p=d.Property(2);var b=d.Blink;int r0=b.Route9Shows;
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*1.6f);yield return new WaitForSeconds(.3f);yield return FaceAt(p.InteriorBounds.center+Vector3.up*1.4f,.4f);
    yield return WaitFor(()=>b.Route9Shows>r0,8f);yield return WaitFor(()=>b.FigureShown,3f);bool was=b.FigureShown&&st.MusicBoxPlaying;d.Title();yield return null;
    bool stopped=!b.Running&&!b.FigureShown&&!st.MusicBoxPlaying&&!d.Busy&&!d.Focusing;
    d.BeginShift(2);d.PaperOpen=false;yield return null;int r1=b.Route9Shows;d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*1.6f);yield return new WaitForSeconds(.3f);yield return FaceAt(p.InteriorBounds.center+Vector3.up*1.4f,.4f);
    yield return WaitFor(()=>b.Route9Shows>r1,8f);d.Docket.Find(e=>e.Property==2).Result=ServiceResult.LeftAtDoor;yield return new WaitForSeconds(1.4f);bool aside=b.Route9Shows==r1+1&&!b.Running&&!b.FigureShown&&!d.Busy;
    Require(was&&stopped&&aside,"June: quit to the title mid-scene and she, her music and the hold all stop; papers already down when she would show and she steps aside, letting go (title "+was+"/"+stopped+", aside "+aside+")");d.BeginShift(0);d.PaperOpen=false;}
   // -- V30: every line he says (or that is said to him on screen) fits the subtitle box - two lines at most, nothing spilling
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var lines=new System.Collections.Generic.List<(string,string)>();
    foreach(var f in typeof(ServiceScript).GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)){string n=f.Name;
     if(n.StartsWith("Read")||n.Contains("Note")||n.StartsWith("Ending")||n.Contains("Summons")||n.StartsWith("Pager")||n.StartsWith("Intro")||n.StartsWith("Recap")||n=="BellPage"||n.StartsWith("Doorstep"))continue;
     var v=f.GetValue(null);if(v is string s1){if(s1.Length>0&&!s1.Contains("\n"))lines.Add((n,s1));}else if(v is string[] arr){for(int k=0;k<arr.Length;k++)if(!string.IsNullOrEmpty(arr[k])&&!arr[k].Contains("\n"))lines.Add((n+"["+k+"]",arr[k]));}}
    for(int i=0;i<6;i++){var pt=ServiceScript.For(i);if(pt==null)continue;foreach(var (n,s2) in new[]{("Inside",pt.Inside),("Reveal",pt.Reveal),("Death",pt.Death)})if(!string.IsNullOrEmpty(s2))lines.Add(("p"+i+"."+n,s2));if(pt.Arrival!=null)for(int k=0;k<pt.Arrival.Length;k++)lines.Add(("p"+i+".Arrival["+k+"]",pt.Arrival[k]));}
    var over=new System.Collections.Generic.List<string>();float worst=0;foreach(var (n,s3) in lines){float h=d.HUD.SubtitleHeight(s3);worst=Mathf.Max(worst,h);if(h>80f)over.Add(n+" ("+h.ToString("F0")+")");}yield return null;
    Require(lines.Count>100&&over.Count==0,"Every line he says fits the subtitle box ("+lines.Count+" lines, tallest "+worst.ToString("F0")+" of 78"+(over.Count>0?"; too tall: "+string.Join(", ",over):"")+")");}
   // -- V30: the world holds its breath before a scripted beat, and comes back after
   {d.BeginShift(0);d.PaperOpen=false;yield return null;d.Audio.Quiet(1.5f,.9f);yield return new WaitForSeconds(1f);float q=d.Audio.QuietK;yield return new WaitForSeconds(2.5f);float back=d.Audio.QuietK;
    Require(q>.6f&&back<.1f,"Before a scripted beat the house sounds fall away, then come back ("+q.ToString("F2")+" -> "+back.ToString("F2")+")");}
   // -- V30: night three at Vale's - upstairs, Mother's room breathes and your eyes go to its door, once
   {st.ResetRoute();ServiceScenes27.GlanceInTests=true;d.BeginShift(2);d.PaperOpen=false;yield return null;var p=d.Property(1);int r0=d.Scenes.RoomBreaths;
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return WaitFor(()=>d.Scenes.RoomBreaths>r0,14f);bool fired=d.Scenes.RoomBreaths==r0+1;
    yield return WaitFor(()=>d.Focusing,4f);yield return WaitFor(()=>!d.Focusing&&!d.Busy,4f);var rv=d.Scene.View.transform;float ang=Vector3.Angle(rv.forward,d.Scenes.RoomLookAt-rv.position);
    yield return new WaitForSeconds(2f);bool once=d.Scenes.RoomBreaths==r0+1;ServiceScenes27.GlanceInTests=false;
    Require(fired&&once&&ang<10f,"Night three, Vale's: upstairs, Mother's room breathes and your eyes are turned to its door - once ("+ang.ToString("F1")+" deg off)");}
   // -- V30: steps that keep pace behind you, a beat after each of yours
   {d.BeginShift(1);d.PaperOpen=false;yield return null;d.Player.SmokePlaceWalker(d.Property(0).Gate.position);yield return new WaitForSeconds(.3f);int e0=d.Audio.Echoes;d.Audio.StartEcho(3);for(int k=0;k<4;k++){d.Audio.Footstep(d.Scene.Walker.transform.position);yield return new WaitForSeconds(.35f);}
    Require(d.Audio.Echoes==e0+3&&d.Audio.EchoLeft==0,"The steps behind you answer yours, one each, and stop ("+(d.Audio.Echoes-e0)+")");}
   // -- V30: a scare makes the view flinch, then it settles
   {d.BeginShift(0);d.PaperOpen=false;yield return null;d.Dread.Pulse(.5f);yield return null;float j1=d.Dread.Jolt;yield return new WaitForSeconds(.4f);
    Require(j1>.3f&&d.Dread.Jolt==0,"A scare makes the view flinch for a moment, then it settles ("+j1.ToString("F2")+")");}
   // -- V30: at Morrow's on night two, walking downstairs before the papers are down, it walks the floor above you
   {ServiceAmbience27.HuntInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);var a27=FindAnyObjectByType<ServiceAmbience27>();int h0=a27?a27.HuntSteps:0;
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);
    Vector3 under=p.OpeningCentre+p.Inward*2.2f;if(a27){var b=p.InteriorBounds;bool found=false;for(float x=b.min.x+1;x<b.max.x-1&&!found;x+=1.2f)for(float z=b.min.z+1;z<b.max.z-1&&!found;z+=1.2f){var q=new Vector3(x,p.Door.position.y,z);
     if(UnityEngine.AI.NavMesh.SamplePosition(q,out var nh,.8f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(nh.position.y-p.Door.position.y)<.8f&&a27.RoomAboveAt(nh.position)){under=nh.position;found=true;}}}
    d.Player.SmokePlaceWalker(under);yield return new WaitForSeconds(.3f);float until=Time.time+40f;int dir=1; /* a ground-floor room with a room above it (her hall is open to the gallery) */
    while(Time.time<until&&a27&&a27.HuntSteps<=h0){d.Player.SmokeWalk=new Vector2(0,dir);yield return new WaitForSeconds(1.2f);dir=-dir;}d.Player.SmokeWalk=Vector2.zero;
    int got=a27?a27.HuntSteps-h0:0;ServiceAmbience27.HuntInTests=false;
    Require(got>0,"Morrow's, night two: walking downstairs before the papers are down, steps cross the floor above you ("+got+")");}
   yield return V30Road();
   // -- every page in the game fits its paper (nothing cut off the bottom, at a size you can read)
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var bad=new System.Collections.Generic.List<string>();int smallest=99;
    foreach(var (name,text,typed) in new[]{("photo",ServiceScript.ReadHarrowPhoto,false),("letter",ServiceScript.ReadValeLetter,false),("bulletin",ServiceScript.ReadMorrowBulletin,true),("sermon",ServiceScript.ReadHarrowSermon,false),("clipping",ServiceScript.ReadValeClipping,true),("bell",ServiceScript.BellPage,false),("summons",ServiceScript.FinaleSummons,true)}){
     d.Scenes.SmokeShow(text,typed);yield return null;yield return null;bool fits=d.Scenes.PageFits;int size=d.Scenes.PageFontSize;smallest=Mathf.Min(smallest,size);if(!fits||size<14)bad.Add(name+" ("+size+")");if(name=="summons")yield return Shot("v29-summons-page");d.Scenes.SmokeClosePage();yield return null;}
    d.Scenes.SmokeShow(string.Join("\n\n",Enumerable.Repeat(ServiceScript.ReadHarrowSermon,4)),false);yield return null;yield return null;bool caught=!d.Scenes.PageFits;d.Scenes.SmokeClosePage();yield return null;
    Require(bad.Count==0&&caught,"Every page fits its paper at the smallest size it may shrink to - and a page four times too long is caught"+(bad.Count>0?" (cut off: "+string.Join(", ",bad)+")":caught?"":" (the check could not fail)"));}
   // -- with everything in his notes (the end of night three), the notes card still shows every word
   {st.ResetRoute();foreach(var k in new[]{"route","sofia","photo","taps","june","door","five","devil","stairs","people","floor","cellar","gate","home","sister","face"})st.Unlock(k,true); // in the order a player learns them
    foreach(var e in ServiceScript.Notes29)st.Unlock(e.Substring(0,e.IndexOf('|')),true);d.PaperOpen=true;yield return null;yield return null;bool fit=d.HUD.NotesFit;int size=d.HUD.NotesFontSize;int n=d.HUD.NotesShown;yield return Shot("v29-notes-full");
    string top=d.HUD.NotesRightText;bool newest=top.StartsWith("- "+ServiceStory29.Text("face"))&&top.Contains(ServiceStory29.Text("sister"));bool all=ServiceScript.Notes29.All(e=>(top+d.HUD.NotesEarlierText).Contains(e.Substring(e.IndexOf('|')+1)));d.PaperOpen=false;
    Require(fit&&all&&newest&&n==ServiceScript.Notes29.Length&&size>=11,"All "+n+" notes are on the cards, every word, at a readable size - the newest (It's June, Dad's sister) at the top beside the docket (size "+size+", "+d.HUD.NotesOnRight+" beside the docket, fit "+fit+", all "+all+", newest "+newest+")");st.ResetRoute();}
   // -- a chapter picked from the title starts from its own night's notes and leaves the saved route's notes alone
   {st.ResetRoute();d.BeginShift(0);d.PaperOpen=false;st.Unlock("stairs",true);st.Commit();string saved=PlayerPrefs.GetString("SERVICE.test.notes29","");
    d.StartChapter(2);d.PaperOpen=false;yield return null;bool chapter=d.NightIndex==2&&st.Knows("home")&&st.Knows("cellar")&&!st.Knows("stairs");st.Unlock("face",true);bool kept=PlayerPrefs.GetString("SERVICE.test.notes29","")==saved;
    d.StartChapter(0);d.PaperOpen=false;yield return null;bool one=st.Known.Count==2&&!st.Knows("face");
    PlayerPrefs.SetInt("SERVICE.test.night",1);d.ContinueRoute();d.PaperOpen=false;yield return null;bool back=st.Knows("stairs")&&!st.Knows("face")&&!st.Knows("home");
    d.StartChapter(0);d.PaperOpen=false;st.Unlock("five",true);foreach(var entry in d.Docket)entry.Result=ServiceResult.Served;d.Player.TeleportCar(new Vector3(-10,.08f,0),Quaternion.identity);d.Player.EnterCar();d.Player.StopEngine();yield return null;int night0=PlayerPrefs.GetInt("SERVICE.test.night",-1);bool filed=d.TryFinishShift();
    yield return WaitFor(()=>!d.Timecard.CardUp,60f);bool routeKept=!PlayerPrefs.GetString("SERVICE.test.notes29","").Contains("five")&&PlayerPrefs.GetInt("SERVICE.test.night",-1)==night0;d.BeginShift(0);d.PaperOpen=false;
    Require(filed&&routeKept,"A chapter's report leaves the saved route as it was - its night and its notes ('Your saved route is kept')");
    Require(chapter&&kept&&one&&back,"A chapter starts from its own night's notes and leaves the saved route's notes as they were; continuing the route brings them back (chapter "+chapter+", kept "+kept+", night one "+one+", back "+back+")");st.ResetRoute();}
   {d.BeginShift(0);d.PaperOpen=false;yield return null;d.Player.SmokePlaceWalker(d.Property(0).Gate.position);yield return new WaitForSeconds(.3f);st.Unlock("photo");yield return null;yield return null;
    bool foot=HudText(ServiceScript.NotesUpdatedFoot);yield return Shot("v29-notes-toast-foot");Require(foot,"On foot the notes line says Tab is in the car");st.ResetRoute();}
   // -- V30: a restarted night forgets what was not filed; night one restarted drops Walter's branch; the clipboard's buttons wait for the card
   {st.ResetRoute();d.BeginShift(1);d.PaperOpen=false;yield return null;st.Unlock("five",true);d.RestartNight();d.PaperOpen=false;yield return null;bool forgot=!st.Knows("five");
    d.CorrellBranch=true;d.BeginShift(0);d.Timecard.Card("x","y",2.5f,true,null);yield return null;yield return null;bool branch=!d.CorrellBranch;bool hidden=d.Timecard.CardUp&&!AnyButton("CLOSE  (TAB)")&&!AnyButton("END THE ROUTE EARLY");
    yield return WaitFor(()=>!d.Timecard.CardUp,30f);yield return null;yield return null;bool live=AnyButton("CLOSE  (TAB)");d.PaperOpen=false;
    Require(forgot&&branch&&hidden&&live,"A restarted night forgets notes not yet filed; restarting night one drops Walter's branch; the clipboard's buttons are not live under the night card (forgot "+forgot+", branch "+branch+", hidden "+hidden+", live "+live+")");}
   // -- the summons says what each household did
   {var s=ServiceScript.FinaleSummons;Require(s.Contains("sister of THOMAS LOWELL")&&ServiceScript.FinaleSummonsThought.Contains("Dad"),"The summons, which every player reads, says June was Dad's sister");
    Require(s.Contains("HARROW, who held the lamp")&&s.Contains("BELL, who carried her down")&&s.Contains("VALE, who shut the door")&&s.Contains("MORROW, who scrubbed the floor")&&s.Contains("CORRELL, who kept the gate shut"),"The summons says what each household did");}
   // -- a night started as a player starts it: the clipboard up a while - nothing said under it - then down: the depot line, then the page
   {d.BeginShift(1);yield return null;string pager0=d.Scenes.LastPager;bool open=d.PaperOpen;yield return new WaitForSeconds(6f);bool quietUnder=d.Scenes.LastPager==pager0&&string.IsNullOrEmpty(d.Notice);
    d.PaperOpen=false;d.SetCursor();yield return WaitFor(()=>d.Notice==ServiceScript.DepotIntro[1],3f);bool depot=d.Notice==ServiceScript.DepotIntro[1];yield return WaitFor(()=>st.Knows("june"),25f);yield return WaitFor(()=>d.Scenes.LastPager==ServiceScript.Pager1,5f); // an earlier test can leave Pager1 as the last page
    Require(st.Knows("june"),"The hospital page on night two puts \"who is June\" in his notes");
    Require(open&&quietUnder&&depot&&d.Scenes.LastPager==ServiceScript.Pager1,"A night started as a player does: nothing is said under the open clipboard; put it down and the depot line comes, then the hospital page (under "+quietUnder+", depot "+depot+")");}
   st.ResetRoute();
  }
  IEnumerator V28(){
   // -- the camera filter can't be turned off (a saved Off comes back as Subtle)
   {int keep=d.Camcorder.Level;d.Camcorder.Set(0);bool floor=d.Camcorder.Level==1;bool neverOff=true;for(int k=0;k<6;k++){d.Camcorder.Cycle();if(d.Camcorder.Level<1)neverOff=false;}
    PlayerPrefs.SetInt(ServiceCamcorder.Pref,0);int loaded=ServiceCamcorder.LoadLevel();bool migrated=loaded==1&&PlayerPrefs.GetInt(ServiceCamcorder.Pref,-1)==1;d.Camcorder.Set(keep);
    Require(floor&&neverOff&&migrated,"The camera filter can't be switched off: Subtle is the lightest, and a saved Off comes back as Subtle");}
   // -- which way: the car pointing away from the next stop says turn around; side-on says which way to pull out; the
   //    mark at the screen edge points the way when the drive is behind you; on foot, the car
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var R=d.Scene.Route;var p=d.Property(0);int i=0;float run=0;for(int k=1;k<R.Length;k++){run+=FlatV(R[k].position-R[k-1].position).magnitude;if(run>p.RoadDistance+90f){i=k;break;}}
    var at=R[i].position;var fw=FlatV(R[Mathf.Min(i+1,R.Length-1)].position-at).normalized;
    d.Player.TeleportCar(at+Vector3.up*.3f,Quaternion.LookRotation(fw));yield return new WaitForSeconds(1.4f);string away=d.Guide.Direction;bool edge=d.Marker.Showing&&d.Marker.Edge;yield return Shot("v28-car-facing-away");
    d.Player.TeleportCar(at+Vector3.up*.3f,Quaternion.LookRotation(-fw));yield return new WaitForSeconds(1.4f);string toward=d.Guide.Direction;
    d.Player.TeleportCar(at+Vector3.up*.3f,Quaternion.LookRotation(Vector3.Cross(Vector3.up,fw)));yield return new WaitForSeconds(1.4f);string across=d.Guide.Direction;
    Require(away.Contains("BEHIND YOU")&&edge,"Car pointing away from the next stop: 'behind you, turn around' and an arrow at the edge ('"+away+"', edge "+edge+")");
    Require((toward.StartsWith("FURTHER")||toward.StartsWith("COMING UP"))&&across.StartsWith("TURN "),"...pointing at it: '"+toward+"'; side-on across the road: '"+across+"'");
    var back=at-fw*24f;if(UnityEngine.AI.NavMesh.SamplePosition(back,out var nh,4f,UnityEngine.AI.NavMesh.AllAreas))back=nh.position;d.Player.SmokePlaceWalker(back);yield return new WaitForSeconds(.3f);
    yield return FaceAt(back-(d.Scene.Car.position-back).normalized*5f+Vector3.up*1.5f,1.4f);yield return new WaitForSeconds(.4f);string foot=d.Guide.Direction;bool carEdge=d.Marker.Showing&&d.Marker.Edge&&d.Guide.ToCar;yield return Shot("v28-foot-facing-away");
    Require(foot.StartsWith("BACK TO THE CAR")&&foot.Contains("BEHIND YOU")&&carEdge,"On foot facing away from the car: '"+foot+"', and the arrow points to the car ("+carEdge+")");}
   // -- Vale's, night one: the door shuts from her hall - and then nothing comes
   {ServiceScenes27.RulesInTests=true;d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(1);int deaths=d.Scenes.DoorDeaths;
    yield return Knock26(p);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*(p.DoorWidth+.8f));yield return new WaitForSeconds(.4f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.8f);
    int leaf=d.NearbyLeaf();bool shut=leaf==1&&d.ToggleDoor(1);yield return new WaitForSeconds(1.6f);float deg=d.Life.DoorOpenDegrees(1);yield return Shot("v28-vale-shut-from-hall");
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);yield return new WaitForSeconds(24f);
    Require(shut&&deg<6f&&!d.Horror.Active&&d.Scenes.DoorDeaths==deaths,"Vale's: 'E Shut the door' from inside her hall - shut, nothing comes in (leaf "+leaf+", "+deg.ToString("F0")+" deg open)");d.Horror.ResetEncounter();}
   // -- Vale's, night two: the rule holds, quicker
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(1);if(d.Life)d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);int deaths=d.Scenes.DoorDeaths;float t0=Time.time;
    yield return WaitFor(()=>d.Horror.Active,22f);float took=Time.time-t0;Require(d.Horror.Active&&d.Horror.PropertyIndex==1&&d.Scenes.DoorDeaths==deaths+1&&took<17f,"Vale's, night two: the door left open - it comes in quicker ("+took.ToString("F1")+" s)");
    yield return WaitFor(()=>d.Horror.Caught,12f);yield return WaitFor(()=>!d.Horror.Caught,8f);d.Horror.ResetEncounter();}
   // -- Vale's, night two, door shut and the papers down: three knocks on the outside of her door; open it and it is on her walk
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(1);int outs=d.Scenes.ValeOutsides;
    yield return Knock26(p);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*(p.DoorWidth+.8f));yield return new WaitForSeconds(.4f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.8f);d.ToggleDoor(1);yield return new WaitForSeconds(1.2f);
    yield return Leave26(p);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*(p.DoorWidth+.8f));yield return new WaitForSeconds(.4f);
    yield return WaitFor(()=>d.Scenes.ValeOutsides>outs,6f);yield return WaitFor(()=>d.Notice==ServiceScript.ValeKnocksOutside,8f);bool knocks=d.Scenes.ValeOutsides==outs+1;
    yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.6f);d.ToggleDoor(1);bool seen=false;float t=Time.time+6f;while(Time.time<t){d.Player.SmokeFace(p.OpeningCentre-p.Inward*5.5f+Vector3.up*1.4f);if(d.Scenes.OutsideShowing&&!seen){seen=true;yield return Shot("v28-vale-on-her-walk");}yield return null;}
    Require(knocks&&seen&&!d.Scenes.OutsideShowing&&!d.Horror.Active,"Vale's, night two: shut in, papers down - knocks on the outside of her door; open it and it is standing on her walk, then gone (knocks "+knocks+", seen "+seen+")");ServiceScenes27.RulesInTests=false;}
   // -- Morrow's, night two: the mat for everybody; and the reveal where you can see it
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);int wipes=d.SecondWipes;var mat=d.Doormat;
    if(mat){var inward=p.Inward;inward.y=0;inward.Normalize();var spot=mat.position+inward*5.5f;if(UnityEngine.AI.NavMesh.SamplePosition(spot,out var sh,3f,UnityEngine.AI.NavMesh.AllAreas))spot=sh.position;d.Player.SmokePlaceWalker(spot);}
    yield return WaitFor(()=>d.SecondWipes>wipes,10f);Require(d.SecondWipes==wipes+1&&!d.FeetWiped,"Morrow's, night two: something steps onto her mat behind you - wiped or not");
    yield return Knock26(p);yield return Leave26(p);yield return WaitFor(()=>d.Horror.Active,6f);bool seenRev=d.Horror.SeenReveal,look=d.Horror.ForcedLook;
    float vis=0;bool revShot=false;float t=Time.time+5f;while(Time.time<t&&d.Horror.Active&&d.Horror.Phase==PursuitPhase.Reveal){var a=d.Horror.Agent.transform.position+Vector3.up*1.4f;var vp=d.Scene.View.WorldToViewportPoint(a);if(vp.z>0&&vp.x>.1f&&vp.x<.9f&&vp.y>.1f&&vp.y<.95f&&ServiceInteraction.Clear(d.Scene.View.transform.position,a,null,d.Scene.Walker.transform)){vis+=Time.deltaTime;if(vis>.45f&&!revShot){revShot=true;yield return Shot("v28-morrow-reveal");}}yield return null;}
    yield return Shot("v28-morrow-after");Require(d.Horror.PropertyIndex==5&&seenRev&&look&&vis>.6f,"Morrow's, night two: papers down - it is on the gallery where you can see it, and you turn to it (in view "+vis.ToString("F1")+" s; result "+d.ResultAt(5)+", phase "+d.Horror.Phase+", index "+d.Horror.PropertyIndex+", seen "+seenRev+", look "+look+", "+d.Horror.SeenInfo+")");d.Horror.ResetEncounter();}
   // -- Bell's, night two: his page says don't come back; come back in and it comes for you
   {ServiceScenes27.RulesInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int fr=d.Scenes.Freezes,ret=d.Scenes.BellReturns,amb=d.Horror.ReturnAmbushes;
    yield return Knock26(p);yield return Leave26(p);Require(d.Books.Flight(p),"(Bell's stairs)");var down=FlatV(d.Books.StairBottom-d.Books.StairTop).normalized;var top=d.Books.StairTop+Vector3.up*.3f;
    d.Player.SmokePlaceWalker(d.Books.StairBottom+down*4f);yield return new WaitForSeconds(.4f);yield return Face(top);
    float t=Time.time+8;while(Time.time<t&&d.Scenes.Freezes==fr){d.Player.SmokeFace(top);d.Player.SmokeWalk=FlatV(d.Scene.Walker.transform.position-d.Books.StairBottom).magnitude>1.6f?Vector2.up*.5f:Vector2.zero;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    yield return WaitFor(()=>d.Books.StairFalls>0&&!d.Busy&&!d.Scenes.Frozen,14f);var bk=d.Books.StairBook;
    if(bk){var from=FlatV(d.Scene.Walker.transform.position-bk.position).normalized;d.Player.SmokePlaceWalker(bk.position+from*1.1f);yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(bk.position);yield return null;}d.Scenes.ReadPage();yield return new WaitForSeconds(.4f);d.Scenes.SmokeClosePage();}
    // out and down his walk, looking away (his door shuts quietly behind you), then back up to it: open it, go in
    var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*6.5f);yield return new WaitForSeconds(.3f);yield return FaceAt(p.Door.position+o*20f+Vector3.up*1.5f,.4f);
    yield return WaitFor(()=>d.Life.DoorOpenDegrees(4)<3f&&!d.Life.DoorMoving(4),6f);bool shutBehind=d.Life.DoorOpenDegrees(4)<3f;
    d.Player.SmokePlaceWalker(p.OpeningCentre-p.Inward*.8f);yield return new WaitForSeconds(.3f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.5f);int leaf=d.NearbyLeaf();if(leaf==4&&d.Life.DoorOpenDegrees(4)<25f)d.ToggleDoor(4);yield return new WaitForSeconds(1.4f);bool reopened=d.Life.DoorOpenDegrees(4)>25f;
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);yield return WaitFor(()=>d.Horror.Active,6f);yield return new WaitForSeconds(.6f);yield return Shot("v28-bell-came-back");
    Require(shutBehind&&reopened&&d.Scenes.BellReturns==ret+1&&d.Horror.Active&&d.Horror.PropertyIndex==4&&d.Horror.ReturnAmbushes==amb,"Bell's, night two: read his page, leave (his door shuts behind you), open it again, go back in - it is on the stairs and it comes for you (shut "+shutBehind+", leaf "+leaf+", reopened "+reopened+")");
    yield return WaitFor(()=>d.Horror.Caught,14f);yield return WaitFor(()=>!d.Horror.Caught,8f);d.Horror.ResetEncounter();ServiceScenes27.RulesInTests=false;}
   // -- inside a house, anywhere in it, the line does not send you up the drive (Vale's upstairs bedroom is along the
   //    same wall as her front door - it used to count as outside)
   {d.BeginShift(0);d.PaperOpen=false;yield return null;foreach(var i in new[]{0,3})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;
    var spot=new Vector3(95.8f,4.41f,226.6f);if(UnityEngine.AI.NavMesh.SamplePosition(spot,out var sh,1.5f,UnityEngine.AI.NavMesh.AllAreas))spot=sh.position;d.Player.SmokePlaceWalker(spot);yield return new WaitForSeconds(1.2f);
    string g=d.Guide.Direction;Require(!g.StartsWith("UP THE DRIVE")&&!g.StartsWith("BACK TO THE CAR"),"Upstairs in Vale's bedroom the line does not send you up the drive ('"+g+"')");}
   // -- V28b: Vale's front door from right inside it (0.4 m): the prompt is there (not the note on its outside), E opens it,
   //    and you are eased back out of its swing
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var p=d.Property(1);yield return Knock26(p);
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*(p.DoorWidth+.8f));yield return new WaitForSeconds(.4f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.6f);
    if(d.Life.DoorOpenDegrees(1)>25f&&d.NearbyLeaf()==1){d.ToggleDoor(1);yield return new WaitForSeconds(1.6f);}bool wasShut=d.Life.DoorOpenDegrees(1)<6f;
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*.4f);yield return new WaitForSeconds(.4f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.5f);
    int leaf=d.NearbyLeaf();bool notNote=d.NearbyNotice()<0;bool opened=leaf==1&&d.ToggleDoor(1);yield return new WaitForSeconds(1.8f);
    float deg=d.Life.DoorOpenDegrees(1);float inBy=Vector3.Dot(d.Scene.Walker.transform.position-p.OpeningCentre,p.Inward);
    Require(wasShut&&leaf==1&&notNote&&opened&&deg>25f&&inBy>=p.DoorWidth+.1f,"Vale's front door from right inside it (0.4 m): 'E Open the door' (not the note), it opens, and you step back out of its swing (shut first "+wasShut+", leaf "+leaf+", note "+!notNote+", "+deg.ToString("F0")+" deg, now "+inBy.ToString("F2")+" m in)");d.Horror.ResetEncounter();}
   // -- V28b: Bell's ambush when you leave on foot - run straight down the drive for the car and you get away
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int am=d.Horror.ReturnAmbushes,caught=d.Horror.Captures;
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    yield return Knock26(p);yield return Leave26(p);d.Horror.ResetEncounter();d.Horror.ArmReturnAmbush();
    var o=Outward(p);var R=p.ApproachRoute;d.Player.SmokePlaceWalker(p.Door.position+o*2.6f);yield return new WaitForSeconds(2.2f);
    float t=Time.time+16;while(Time.time<t&&d.Horror.ReturnAmbushes==am){var dn=FlatV(R[0]-d.Scene.Walker.transform.position);d.Player.SmokeFace(d.Scene.Walker.transform.position+dn+Vector3.up*1.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    bool fired=d.Horror.ReturnAmbushes==am+1;float t0=Time.time;
    yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);float gap=d.Horror.Agent?FlatV(d.Horror.Agent.transform.position-d.Scene.Walker.transform.position).magnitude:-1;bool atCar=d.CanEnterCar&&!d.Horror.Caught;
    bool doorEscape=false,clean=false;if(atCar){d.Player.EnterCar();yield return null;doorEscape=d.Horror.Phase==PursuitPhase.Escaped;d.Player.StartEngine();clean=!d.Player.FailedIgnition;float u=Time.time+6;while(Time.time<u&&d.Horror.Active&&!d.Horror.Caught){if(d.Player.EngineRunning)d.Player.SmokeThrottle=1;yield return null;}d.Player.SmokeThrottle=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.6f);d.Player.SmokeBrake=false;}
    Require(fired&&atCar&&doorEscape&&clean&&!d.Horror.Caught&&d.Horror.Captures==caught,"Bell's, night two: his door bangs open as you go down the drive - run for the car, start it, drive: you get away (fired "+fired+", in the car and away "+doorEscape+", started first time "+clean+", at the car "+atCar+" after "+(Time.time-t0).ToString("F1")+" s with it "+gap.ToString("F1")+" m behind, caught "+d.Horror.Caught+")");
    d.Horror.ResetEncounter();}
   // -- V28b: caught at Bell's: the retry at the gate is clean - walk back in, leave the papers, nothing comes again
   {ServiceScenes27.RulesInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);
    int fr0=d.Scenes.Freezes;yield return Knock26(p);yield return Leave26(p);d.Horror.ResetEncounter();
    // his page first (the freeze, the book), so walking back in after the retry WOULD be 'coming back' - BellCaught must stop it
    bool warned=false;if(d.Books.Flight(p)){var dn0=FlatV(d.Books.StairBottom-d.Books.StairTop).normalized;var top0=d.Books.StairTop+Vector3.up*.3f;int fall0=d.Books.StairFalls;d.Player.SmokePlaceWalker(d.Books.StairBottom+dn0*4f);yield return new WaitForSeconds(.4f);yield return Face(top0);{float tf=Time.time+8;while(Time.time<tf&&d.Scenes.Freezes==fr0){d.Player.SmokeFace(top0);d.Player.SmokeWalk=FlatV(d.Scene.Walker.transform.position-d.Books.StairBottom).magnitude>1.6f?Vector2.up*.5f:Vector2.zero;yield return null;}d.Player.SmokeWalk=Vector2.zero;}
     yield return WaitFor(()=>d.Books.StairFalls>fall0&&!d.Busy&&!d.Scenes.Frozen,14f);yield return new WaitForSeconds(1.2f);var bk=d.Books.StairBook;
     if(bk){var from=FlatV(d.Scene.Walker.transform.position-bk.position).normalized;d.Player.SmokePlaceWalker(bk.position+from*1.1f);yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(bk.position);yield return null;}if(d.Scenes.CanReadPage){d.Scenes.ReadPage();yield return new WaitForSeconds(.4f);warned=d.Scenes.PageOpen;d.Scenes.SmokeClosePage();}}}
    d.Horror.ArmReturnAmbush();int am=d.Horror.ReturnAmbushes,ret=d.Scenes.BellReturns;
    var o=Outward(p);var R=p.ApproachRoute;d.Player.SmokePlaceWalker(p.Door.position+o*2.6f);yield return new WaitForSeconds(2.2f);
    float t=Time.time+16;while(Time.time<t&&d.Horror.ReturnAmbushes==am){var dn=FlatV(R[0]-d.Scene.Walker.transform.position);d.Player.SmokeFace(d.Scene.Walker.transform.position+dn+Vector3.up*1.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    yield return WaitFor(()=>d.Horror.Caught,14f);bool caught=d.Horror.Caught;yield return WaitFor(()=>!d.Horror.Caught&&!d.Horror.Active,10f);
    bool pending=d.ResultAt(4)==ServiceResult.Pending;yield return Leave26(p);yield return new WaitForSeconds(3f);bool calmIn=!d.Horror.Active;bool rearmed=d.Horror.ReturnState.StartsWith("armed True");
    d.Player.SmokePlaceWalker(p.Door.position+o*9f);yield return new WaitForSeconds(3f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);yield return new WaitForSeconds(4f);
    Require(warned&&!rearmed&&caught&&pending&&calmIn&&!d.Horror.Active&&d.ResultAt(4)==ServiceResult.LeftAtDoor&&d.Horror.ReturnAmbushes==am+1&&d.Scenes.BellReturns==ret,"Bell's, night two: his page read, caught once, the retry is clean - papers left again (the door ambush not re-armed), out and back in, nothing comes (page "+warned+", re-armed "+rearmed+", caught "+caught+", retry pending "+pending+", calm "+calmIn+", ambushes "+(d.Horror.ReturnAmbushes-am)+", returns "+(d.Scenes.BellReturns-ret)+")");
    d.Horror.ResetEncounter();ServiceScenes27.RulesInTests=false;}
   // -- V28b: Morrow's night two, the way a person runs it: out of her door and down her drive to the car
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1,4})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(5);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);d.Horror.Begin(5);yield return new WaitForSeconds(1.5f);float t0=Time.time;
    yield return Sprint(p.Door.position+o*1.8f,true,30,()=>d.Horror.Caught);yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);
    float gap=d.Horror.Agent?Vector3.Distance(d.Horror.Agent.transform.position,d.Scene.Walker.transform.position):-1;bool atCar=!d.Horror.Caught&&d.CanEnterCar;if(atCar){d.Player.EnterCar();yield return null;}
    Require(atCar&&d.Horror.Phase==PursuitPhase.Escaped,"Morrow's, night two: out of her door and down her drive at a run - you reach the car and get away ("+(Time.time-t0).ToString("F1")+" s, it "+gap.ToString("F1")+" m behind, winded "+d.Player.WindedCount+" times)");d.Horror.ResetEncounter();}
   // -- V28b: Bell's, night two, come back in: it comes down his stairs at you - turn, run out and down his drive: you reach the car
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(4);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*3f);yield return new WaitForSeconds(.3f);
    /* the night card from BeginShift holds your input for its first seconds - in play you never walk back in under it */yield return WaitFor(()=>!d.InputBlocked&&!d.Busy,10f);
    var top=d.Books.Flight(p)&&d.Books.StairKnown?d.Books.StairTop:p.EntitySpawn.position;var spawn=UnityEngine.AI.NavMesh.SamplePosition(top,out var sh,1.5f,UnityEngine.AI.NavMesh.AllAreas)?sh.position:p.EntitySpawn.position;
    yield return FaceAt(top+Vector3.up*.4f,.3f);d.Horror.BeginAt(4,spawn,true);bool stalk=d.Horror.StairStalk;var from=d.Horror.Agent?d.Horror.Agent.transform.position:Vector3.zero;yield return new WaitForSeconds(1.2f);float t0=Time.time;
    yield return Sprint(p.Door.position+o*1.8f,true,30,()=>d.Horror.Caught);yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);
    float gap=d.Horror.Agent?Vector3.Distance(d.Horror.Agent.transform.position,d.Scene.Walker.transform.position):-1;bool atCar=!d.Horror.Caught&&d.CanEnterCar;if(atCar){d.Player.EnterCar();yield return null;}
    Require(stalk&&atCar&&d.Horror.Phase==PursuitPhase.Escaped,"Bell's, night two, come back in: it comes down the stairs at you - out of his door and down his drive at a run, you reach the car and get away (stalks "+stalk+", from "+from.ToString("F1")+", "+(Time.time-t0).ToString("F1")+" s, it "+gap.ToString("F1")+" m behind, winded "+d.Player.WindedCount+" times)");d.Horror.ResetEncounter();}
   // -- V28b (audit): night three at Vale's - shut her door behind you as her note says, leave the papers: the chase starts, the
   //    door bangs open, you run out and get away
   {ServiceScenes27.RulesInTests=true;d.BeginShift(2);d.PaperOpen=false;if(d.Scene.LateRoad)d.Scene.LateRoad.SetActive(true);yield return null;var p=d.Property(1);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    yield return Knock26(p);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*(p.DoorWidth+.8f));yield return new WaitForSeconds(.4f);yield return FaceAt(p.OpeningCentre+Vector3.up*1.2f,.6f);
    if(d.Life.DoorOpenDegrees(1)>25f&&d.NearbyLeaf()==1){d.ToggleDoor(1);yield return new WaitForSeconds(1.6f);}bool shut=d.Life.DoorOpenDegrees(1)<6f;
    yield return Leave26(p);yield return WaitFor(()=>d.Horror.Active,8f);bool began=d.Horror.Active;yield return WaitFor(()=>d.Life.DoorOpenDegrees(1)>25f,1.5f);bool banged=d.Life.DoorOpenDegrees(1)>25f;
    /* V29: you run at the slam - night three does not wait for you to watch it come */yield return Sprint(p.Door.position+o*1.8f,true,30,()=>d.Horror.Caught);yield return RunDrive(p,()=>d.Horror.Caught||d.CanEnterCar);
    bool atCar=!d.Horror.Caught&&d.CanEnterCar;if(atCar){d.Player.EnterCar();yield return null;}
    Require(shut&&began&&banged&&atCar&&d.Horror.Phase==PursuitPhase.Escaped,"Vale's, night three: shut her door behind you, papers down - it comes, her door bangs open, you run out and get away (shut "+shut+", began "+began+", door open "+banged+", at the car "+atCar+")");d.Horror.ResetEncounter();ServiceScenes27.RulesInTests=false;}
   // -- V28b (audit): Morrow's bulletin cannot be read through her front wall from the porch
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(5);var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable — morrow-bulletin");bool can=true;
    if(t){var o=Outward(p);var outside=t.position+o*1.2f;if(UnityEngine.AI.NavMesh.SamplePosition(outside,out var nh,1.5f,UnityEngine.AI.NavMesh.AllAreas))outside=nh.position;d.Player.SmokePlaceWalker(outside);yield return new WaitForSeconds(.3f);yield return FaceAt(t.position,.5f);can=d.Scenes.CanReadPage;}
    Require(t&&!can,"Morrow's bulletin is not offered through her front wall from outside ("+(t?"looked from "+FlatV(d.Scene.Walker.transform.position-t.position).magnitude.ToString("F1")+" m":"no bulletin")+")");}
   // -- V28b (review): night three at Vale's, let in (knocked): standing at her desk and aimed at the clipping beside the
   //    delivery point, E reads the clipping - it does not leave the papers (which would start the chase and lose the page)
   {d.BeginShift(2);d.PaperOpen=false;if(d.Scene.LateRoad)d.Scene.LateRoad.SetActive(true);yield return null;var p=d.Property(1);d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);yield return Knock26(p);bool access=d.AccessGranted(1);
    var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable — vale-clipping");bool desk=false,page=false,read=false;int tried=0,canRead=0,deskSeen=0;
    // stand where both the clipping and the papers' place are in reach (round the desk, a step off it), aimed at the clipping
    if(t)for(int a=0;a<24&&!(desk&&page);a++)foreach(float r in new[]{1.0f,1.25f}){var q=t.position+Quaternion.Euler(0,a*15,0)*Vector3.forward*r;
      if(!UnityEngine.AI.NavMesh.SamplePosition(q,out var sh,1.0f,UnityEngine.AI.NavMesh.AllAreas)||Mathf.Abs(sh.position.y-t.position.y)>1.9f||!ServiceInteraction.Clear(sh.position+Vector3.up*1.6f,t.position,t.parent,d.Scene.Walker.transform))continue;
      d.Player.SmokePlaceWalker(sh.position);yield return new WaitForSeconds(.2f);for(int k=0;k<3;k++){yield return Face(t.position);yield return null;}tried++;if(d.Scenes.CanReadPage)canRead++;desk=d.NearbyDoor()==1;if(desk)deskSeen++;page=d.PaperBeatsDesk(1);if(desk&&page)break;}
    if(desk&&page){d.UseOnFoot();yield return new WaitForSeconds(.5f);read=d.Scenes.PageOpen&&d.Scenes.LastReadable=="vale-clipping";d.Scenes.SmokeClosePage();yield return new WaitForSeconds(.3f);}
    Require(t&&desk&&page&&read&&!d.Horror.Active&&d.ResultAt(1)==ServiceResult.Pending,"Vale's, night three, at her desk: aimed at the clipping beside the papers' place, E reads it and leaves nothing (let in "+access+", stands tried "+tried+", readable at "+canRead+", desk at "+deskSeen+"; desk in reach "+desk+", paper wins "+page+", read "+read+", chase "+d.Horror.Active+")");d.Horror.ResetEncounter();}
   // -- V28b (audit): Bell's, night two: the straight walk from his door to the back room sets off the stair freeze
   {ServiceScenes27.RulesInTests=true;d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(4);int fr=d.Scenes.Freezes;yield return Knock26(p);
    d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*.8f);yield return new WaitForSeconds(.3f);yield return Face(p.TableApproach.position+Vector3.up*1.4f);
    yield return Sprint(p.TableApproach.position,false,20,()=>d.Scenes.Freezes>fr);yield return WaitFor(()=>!d.Scenes.Frozen&&!d.Busy,14f);
    Require(d.Scenes.Freezes>fr,"Bell's, night two: walking straight from his door to the back room, the stairs freeze you on the way (freezes "+(d.Scenes.Freezes-fr)+")");d.Horror.ResetEncounter();ServiceScenes27.RulesInTests=false;}
   // -- V28b (audit): Harrow's watcher stands BEHIND you ('right behind me, don't turn around'), not in front
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(3);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);
    d.Horror.Begin(3);yield return new WaitForSeconds(.3f);var ag=d.Horror.Agent;float dot=ag?Vector3.Dot(FlatV(d.Scene.View.transform.forward).normalized,FlatV(ag.transform.position-d.Scene.View.transform.position).normalized):1;
    Require(ag&&d.Horror.Active&&dot<-.3f,"Harrow's watcher stands behind you when it breathes (facing "+dot.ToString("F2")+")");d.Horror.ResetEncounter();}
   // -- V28b (review): Harrow's, night two: papers down, and in the car before it breathes - it does not start behind a driver
   {d.BeginShift(1);d.PaperOpen=false;yield return null;var p=d.Property(3);d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    int bu=d.Scenes.Buildups;yield return Knock26(p);yield return Leave26(p);bool left=d.ResultAt(3)!=ServiceResult.Pending;d.Player.EnterCar();yield return null;float tw=Time.time+9;while(Time.time<tw&&!d.Horror.Active&&!d.Horror.Caught)yield return null;bool built=d.Scenes.Buildups>bu;
    Require(left&&built&&d.Player.InCar&&!d.Horror.Active&&!d.Horror.Caught,"Harrow's, night two: papers down, then in the car before it breathes - it does not come for a driver (papers "+left+", build-up "+built+", in car "+d.Player.InCar+", came "+d.Horror.Active+")");d.Horror.ResetEncounter();}
   // -- the story: what you can pick up and read, each on its night
   foreach(var (night,key,prompt) in new[]{(0,"harrow-photo","Look behind the photograph"),(1,"vale-letter","Read the letter"),(1,"morrow-bulletin","Read the bulletin"),(2,"vale-clipping","Read the clipping")}){
    d.BeginShift(night);d.PaperOpen=false;if(night==2&&d.Scene.LateRoad)d.Scene.LateRoad.SetActive(true);yield return null;var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable — "+key);
    bool shown=t&&t.gameObject.activeInHierarchy;bool ok=false;string got="";
    if(t){Vector3 stand=t.position;float best=99;for(int a=0;a<24;a++){var dv=Quaternion.Euler(0,a*15,0)*Vector3.forward;var q=t.position+dv*1.25f;if(UnityEngine.AI.NavMesh.SamplePosition(q,out var h,.7f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(h.position.y-t.position.y)<1.9f&&ServiceInteraction.Clear(h.position+Vector3.up*1.6f,t.position,t.parent,d.Scene.Walker.transform)){float dd=Vector3.Distance(h.position,q);if(dd<best){best=dd;stand=h.position;}}}
     d.Player.SmokePlaceWalker(stand);yield return new WaitForSeconds(.3f);for(int k=0;k<4&&!d.Scenes.CanReadPage;k++){yield return Face(t.position);yield return null;}
     got=d.Scenes.ReadPrompt;if(d.Scenes.CanReadPage){d.Scenes.ReadPage();yield return new WaitForSeconds(.5f);yield return Shot("v28-read-"+key);ok=d.Scenes.PageOpen&&d.Scenes.LastReadable==key;d.Scenes.SmokeClosePage();yield return null;}}
    Require(shown&&ok&&got.Contains(prompt),"The story: '"+prompt+"' at "+key+" on night "+(night+1)+" (prompt '"+got+"')");}
   {d.BeginShift(0);d.PaperOpen=false;yield return null;var t=d.Scene.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name=="V28 readable — vale-letter");Require(t&&!t.gameObject.activeInHierarchy,"...and each only on its own night (Vale's letter is not there on night one)");}
  }
  // V28 ("furniture still misplaced"): does anything in the houses move at run time? Every prop as saved in the scene
  // (Resources/V28/props28.txt, written by the PropDump28 editor stage) against where it is in the running game - at the
  // start, and a few seconds into each night (the scripts that set nights up run then).
  static string RunPath(Transform t){var s=t.name;while(t.parent){t=t.parent;s=t.name+"/"+s;}return s.Replace((char)10,' ');}
  IEnumerator PropDiff28(){var ta=Resources.Load<TextAsset>("V28/props28");var sb=new System.Text.StringBuilder();if(!ta){Require(false,"props28 list present");yield break;}
   var live=new Dictionary<string,Transform>();foreach(var t in d.Scene.GetComponentsInChildren<Transform>(true)){var k=RunPath(t);if(!live.ContainsKey(k))live[k]=t;}
   var rows=ta.text.Split((char)10).Where(l=>l.Contains((char)9)).Select(l=>l.TrimEnd((char)13).Split((char)9)).ToList();
   int total=0;
   foreach(var (night,label) in new[]{(-1,"at load"),(0,"night one"),(1,"night two"),(2,"night three")}){
    if(night>=0){d.BeginShift(night);d.PaperOpen=false;if(night==2&&d.Scene.LateRoad)d.Scene.LateRoad.SetActive(true);yield return new WaitForSeconds(6f);}
    int moved=0,missing=0,toggled=0;
    foreach(var r in rows){if(!live.TryGetValue(r[0],out var t)){missing++;if(missing<=5)sb.AppendLine($"[{label}] MISSING {r[0]}");continue;}
     var want=new Vector3(float.Parse(r[1],System.Globalization.CultureInfo.InvariantCulture),float.Parse(r[2],System.Globalization.CultureInfo.InvariantCulture),float.Parse(r[3],System.Globalization.CultureInfo.InvariantCulture));
     var wr=Quaternion.Euler(float.Parse(r[4],System.Globalization.CultureInfo.InvariantCulture),float.Parse(r[5],System.Globalization.CultureInfo.InvariantCulture),float.Parse(r[6],System.Globalization.CultureInfo.InvariantCulture));
     float dp=Vector3.Distance(want,t.position),da=Quaternion.Angle(wr,t.rotation);bool act=t.gameObject.activeInHierarchy,wact=r[7]=="1";
     if(dp>.01f||da>1f){moved++;sb.AppendLine($"[{label}] MOVED {r[0].Replace("SERVICE — Hollis County/","")} by {dp:F3} m / {da:F1} deg (now {t.position:F2}, saved {want:F2})");}
     if(act!=wact){toggled++;if(toggled<=40)sb.AppendLine($"[{label}] {(act?"SHOWN":"HIDDEN")} {r[0].Replace("SERVICE — Hollis County/","")}");}}
    sb.AppendLine($"== {label}: {rows.Count} saved, {moved} moved, {toggled} shown/hidden differently, {missing} missing");total+=moved;}
   File.WriteAllText(Path.Combine(dir,"propdiff.txt"),sb.ToString());Require(true,"prop diff written ("+total+" moves in all)");}
  static void DriveProgress25(ServiceProperty p,Vector3 at,out float lateral){lateral=float.MaxValue;var r=p.ApproachRoute;for(int i=1;i<r.Length;i++){var a=r[i-1];var b=r[i];a.y=b.y=at.y;var ab=b-a;float len=ab.magnitude;if(len<1e-4f)continue;float k=Mathf.Clamp01(Vector3.Dot(at-a,ab)/(len*len));lateral=Mathf.Min(lateral,Vector3.Distance(at,a+ab*k));}}
  IEnumerator V23(){
   var hud=d.GetComponentInChildren<ServiceHUD>();
   // -- the stamina meter: there on foot, draining while you sprint, not shown in the car
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(3);d.Player.SmokePlaceWalker(p.ApproachRoute[2]);yield return new WaitForSeconds(1.6f);
    Require(hud&&hud.StaminaShown>.2f,"The stamina meter shows on foot ("+(hud?hud.StaminaShown:0).ToString("F2")+")");float w0=hud.StaminaFillWidth;
    yield return Sprint(p.ApproachRoute[p.ApproachRoute.Length-1],true,3f,()=>false);d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;
    Require(hud.StaminaFillWidth<w0-20&&hud.StaminaShown>.8f,"...it drains, bright, while you sprint ("+w0.ToString("F0")+" -> "+hud.StaminaFillWidth.ToString("F0")+" px)");yield return Shot("v23-stamina");
    d.Player.EnterCar();yield return new WaitForSeconds(1.6f);Require(hud.StaminaShown<.05f,"...and it is not shown in the car");}
   // -- the torch eases down on a door note at arm's length (it burned the note to blank white)
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(3);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*.8f);d.Scene.Flashlight.enabled=true;yield return new WaitForSeconds(.4f);yield return Face(p.NoticePoint.position);yield return new WaitForSeconds(.8f);
    float near=d.TorchExposure.Scale;yield return Shot("v23-note-torch");d.Player.SmokePlaceWalker(p.Door.position+o*4.5f);yield return new WaitForSeconds(.3f);yield return Face(p.NoticePoint.position);yield return new WaitForSeconds(1.4f);float far=d.TorchExposure.Scale;
    Require(near<.45f&&far>.85f,$"The torch eases down on the door note at arm's length (x{near:F2} at 0.8 m, x{far:F2} at 4.5 m)");}
   // -- Rex: calm in front of you while you look round, solid, a call from inside, and petting once Walter has him
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(0);var A=p.ApproachRoute;yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(A[Mathf.Min(8,A.Length-1)]);
    float t=Time.time+9;while(d.Life.Mode!=ServiceLife.DogMode.Escort&&Time.time<t){d.Player.SmokeFace(p.Door.position);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    Require(d.Life.Mode==ServiceLife.DogMode.Escort,"Rex comes out to walk you up ("+d.Life.Mode+")");yield return new WaitForSeconds(1.5f);
    float travel0=d.Life.DogTravel;float yaw=0,end=Time.time+4;while(Time.time<end){yaw+=Time.deltaTime*110;d.Player.SmokeLook(yaw,5);yield return null;}
    float moved=d.Life.DogTravel-travel0;Require(moved<3f,"Looking round on the spot does not send Rex running in circles ("+moved.ToString("F1")+" m in 4 s)");
    var dg=d.Life.DogPosition;var from=dg+FlatV(d.Scene.Walker.transform.position-dg).normalized*2.2f;d.Player.SmokePlaceWalker(from);yield return new WaitForSeconds(.2f);float minD=9,jump=0;var prev=d.Life.DogPosition;
    end=Time.time+2.2f;while(Time.time<end){d.Player.SmokeFace(d.Life.DogPosition);d.Player.SmokeWalk=Vector2.up;var dp=d.Life.DogPosition;jump=Mathf.Max(jump,Vector3.Distance(dp,prev)/Mathf.Max(Time.deltaTime,1e-3f));prev=dp;minD=Mathf.Min(minD,Vector3.Distance(FlatV(dp),FlatV(d.Scene.Walker.transform.position)));yield return null;}d.Player.SmokeWalk=Vector2.zero;
    Require(minD>.4f&&jump<8f,$"Walking into Rex does not go through or shove him ({minD:F2} m at closest, {jump:F1} m/s at most)");
    // V23: Rex at the foot of the steps (where the tour walked into him and stuck) - you still get up to the door
    {var R=p.ApproachRoute;var foot=R[R.Length-1];d.Life.SmokePlaceDog(foot);var start=R[Mathf.Max(0,R.Length-4)];d.Player.SmokePlaceWalker(start);yield return new WaitForSeconds(.2f);
     var np=new UnityEngine.AI.NavMeshPath();UnityEngine.AI.NavMesh.SamplePosition(start,out var ns,1.5f,UnityEngine.AI.NavMesh.AllAreas);UnityEngine.AI.NavMesh.SamplePosition(p.Door.position+Outward(p)*.9f,out var ne,2f,UnityEngine.AI.NavMesh.AllAreas);
     UnityEngine.AI.NavMesh.CalculatePath(ns.position,ne.position,UnityEngine.AI.NavMesh.AllAreas,np);var cs=np.corners.Length>1?np.corners:new[]{start,p.Door.position};int ci=1;float tw=Time.time+8;bool reached=false;int yields0=d.Life.Yields;
     while(Time.time<tw){var wp=d.Scene.Walker.transform.position;if(FlatV(p.Door.position-wp).magnitude<1.7f){reached=true;break;}if(ci<cs.Length-1&&FlatV(cs[ci]-wp).magnitude<.4f)ci++;var aim=ci<cs.Length?cs[ci]:p.Door.position;
      d.Player.SmokeFace(aim+Vector3.up*1.5f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
     Require(reached,$"Rex at the foot of Correll's steps does not hold you off the door ({FlatV(p.Door.position-d.Scene.Walker.transform.position).magnitude:F1} m short, dog {d.Life.Mode}, body yielded {d.Life.Yields-yields0}x)");}
    // knock: somebody calls out before the door opens; Walter hushes the dog
    int calls=d.WhosThereCalls;d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(0,ServiceResult.Served);
    bool heard=false;t=Time.time+20;while(d.Busy&&Time.time<t){if(d.Dialogue.Active&&d.Dialogue.Line==ServiceScript.WhosThere(0,0))heard=true;yield return null;}
    Require(d.WhosThereCalls==calls+1&&heard,"Knock at Correll's: \"Who's out there?\" from inside before the door opens");
    Require(ServiceResidents.LastWalkPlayback>=.55f&&ServiceResidents.LastWalkPlayback<=1.1f&&ServiceResidents.LastWalkPace<1.6f,$"Walter steps at his stride (pace {ServiceResidents.LastWalkPace:F2} m/s, cycle at x{ServiceResidents.LastWalkPlayback:F2})");
    t=Time.time+40;while(d.Life.Mode!=ServiceLife.DogMode.Hushed&&d.Life.Mode!=ServiceLife.DogMode.Home&&Time.time<t)yield return null;
    var dn=d.Life.DogPosition;d.Player.SmokePlaceWalker(dn+FlatV(dn-p.Door.position).normalized*1.5f); // the yard side of him (he never climbs the steps to you)
    yield return new WaitForSeconds(.4f);yield return Face(d.Life.PetPoint);yield return null;
    var hearth=p.GetComponentInChildren<ServiceHearth>();Require(hearth&&hearth.Lit&&hearth.Glow&&hearth.Glow.enabled,"A fire burning in Correll's hearth on night one");
    {float tf=Time.time+1.5f;while(hearth.LiveFlames<6&&Time.time<tf)yield return null;}
    Require(hearth.FireBox&&hearth.FireBox.activeInHierarchy&&hearth.LiveFlames>5,"...flames you can see in its firebox ("+hearth.LiveFlames+" flame sprites)");
    Require(d.CanPetDog,"\"Pet Rex\" offered once Walter has hushed him ("+d.Life.Mode+")");int pets=d.Life.Pets;Require(d.TryPetDog(),"Pet him");t=Time.time+4;float petNear=99;while(d.Busy&&Time.time<t){petNear=Mathf.Min(petNear,FlatV(d.Life.DogPosition-d.Scene.Walker.transform.position).magnitude);yield return null;}
    Require(petNear<1f,"Rex comes in under your hand to be petted ("+petNear.ToString("F2")+" m, "+d.Life.PetStop+")");
    Require(d.Life.Pets==pets+1&&(d.Notice==ServiceScript.PetRex[0]||d.Notice==ServiceScript.PetRexAgain),"...he stands for it ('"+d.Notice+"')");yield return Shot("v23-pet-rex");}
   // -- night one: Harrow served, its door shut behind you; a few steps on it creaks open and the lights die
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(3);var o=Outward(p);d.Docket.Find(e=>e.Property==0).Result=ServiceResult.Served;
    d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);d.Attempt(3,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;yield return new WaitForSeconds(.4f);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(3,ServiceResult.LeftAtDoor);t=Time.time+6;while(d.Busy&&Time.time<t)yield return null;
    Require(d.ResultAt(3)!=ServiceResult.Pending,"Harrow served on night one");
    var step=p.OpeningCentre-p.Inward*1.6f;d.Player.SmokePlaceWalker(step);yield return new WaitForSeconds(.3f);yield return Face(p.OpeningCentre+Vector3.up*1.2f);yield return null;Require(d.ToggleDoor(3),"Shut Harrow's door behind you");yield return new WaitForSeconds(1.5f);
    int lit=p.GetComponentsInChildren<Light>().Count(l=>l.enabled);var R=p.ApproachRoute;Vector3 away=R[0];for(int i=R.Length-1;i>=0;i--)if(Vector3.Distance(R[i],p.Door.position)>8){away=R[i];break;}
    d.Player.SmokePlaceWalker(away);yield return null;yield return Face(p.Door.position+Vector3.up*1.2f);t=Time.time+8;while(d.Omens.DoorBeats==0&&Time.time<t)yield return null;
    Require(d.Omens.DoorBeats==1,"A few steps on, Harrow's door creaks");t=Time.time+10;while(d.Omens.DoorBeatRunning&&Time.time<t)yield return null;
    int after=p.GetComponentsInChildren<Light>().Count(l=>l.enabled);Require(d.Life.DoorOpenDegrees(3)>40&&!d.ShutByPlayer(3),"...and swings open by itself ("+d.Life.DoorOpenDegrees(3).ToString("F0")+" deg)");
    Require(lit>0&&after==0,$"...and the lights go out ({lit} lit before, {after} after)");yield return Shot("v23-door-beat");
    var hz=p.GetComponentInChildren<ServiceHearth>();
    if(hz){float tf=Time.time+2.5f;while(hz.LiveFlames>0&&Time.time<tf)yield return null;Require(!hz.Lit&&hz.LiveFlames==0&&hz.FireBox&&hz.FireBox.activeInHierarchy,"...and Harrow's fire dies down to embers ("+hz.LiveFlames+" flames left)");}
    d.BeginShift(0);yield return null;yield return null;Require(p.GetComponentsInChildren<Light>().Count(l=>l.enabled)>0,"The lights are back for the next shift");
    if(hz){float tf=Time.time+1.5f;while(hz.LiveFlames<6&&Time.time<tf)yield return null;Require(hz.Lit&&hz.LiveFlames>5,"...and the fire is going again ("+hz.LiveFlames+" flames)");
     d.BeginShift(1);yield return null;yield return null;Require(!hz.Tonight&&hz.FireBox&&!hz.FireBox.activeInHierarchy,"Night two nobody keeps Harrow's fire: the iron cover is back over the hearth");d.BeginShift(0);yield return null;}}
   // -- books: leave the papers in Vale's study and a volume comes off the shelf
   {ServiceBooks.Force=true;d.BeginShift(0);d.PaperOpen=false;var p=d.Property(1);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);d.Attempt(1,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);int falls=d.Books.Falls;d.Attempt(1,ServiceResult.LeftAtDoor);t=Time.time+9;while(d.Books.Falls==falls&&Time.time<t)yield return null;
    Require(d.Books.Falls==falls+1&&d.Books.LastHouse==1,"Leave the papers at Vale's: a book comes off the shelf");yield return new WaitForSeconds(3f);
    Require(d.Books.LastLanding.y<p.TableApproach.position.y+.4f&&d.Books.LastOut>.3f,"...and lands on the floor in front of the shelf ("+(d.Books.LastLanding.y-p.TableApproach.position.y).ToString("F2")+" m above the study floor, "+d.Books.LastOut.ToString("F2")+" m out from the row)");yield return Shot("v23-book-fell");ServiceBooks.Force=false;}
   // -- Morrow's doormat: wipe your feet and nothing comes for you there on night two
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1,4})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(5);Require(d.Doormat!=null,"A doormat at Morrow's door");
    Require(d.EncounterTonight(5),"Night two at Morrow's: something comes for you if you walk in on her clean floor");
    d.Player.SmokePlaceWalker(d.Doormat.position+Vector3.up*.08f);yield return new WaitForSeconds(.4f);Require(d.CanWipeFeet,"Standing on the mat offers \"Wipe your feet\"");yield return Shot("v23-doormat");
    Require(d.TryWipeFeet(),"Wipe them");float t=Time.time+3;while(d.Busy&&Time.time<t)yield return null;Require(d.FeetWiped&&d.EncounterTonight(5),"Feet wiped - on night two it makes no difference (V26): something still comes for you at Morrow's");
    var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.3f);yield return Face(p.KnockPoint.position);d.Attempt(5,ServiceResult.Served);t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;if(d.Life)d.Life.OpenDoor(p,true);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(5,ServiceResult.LeftAtDoor);t=Time.time+8;while(d.Busy&&Time.time<t)yield return null;yield return new WaitForSeconds(.5f);
    Require(d.ResultAt(5)!=ServiceResult.Pending&&(d.Horror.Active||d.Horror.Caught)&&d.Horror.PropertyIndex==5,"...and leaving the papers upstairs, it comes anyway");d.Horror.ResetEncounter();}
   // -- the watcher at Harrow on night two stands well off
   {d.BeginShift(1);d.PaperOpen=false;d.Docket.Find(e=>e.Property==0).Result=ServiceResult.Served;var p=d.Property(3);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);d.Attempt(3,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(3,ServiceResult.LeftAtDoor);t=Time.time+8;while(!d.Horror.Active&&Time.time<t)yield return null;
    Require(d.Horror.Active&&d.Horror.WatcherDistance>=4.5f,"The watcher at Harrow's stands well off ("+d.Horror.WatcherDistance.ToString("F1")+" m)");d.Horror.ResetEncounter();}
   // -- Bell's return ambush has its chase score
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(4);var o=Outward(p);
    d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);d.Attempt(4,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(4,ServiceResult.LeftAtDoor);t=Time.time+4;while(d.Busy&&Time.time<t)yield return null;
    int before=d.Horror.ReturnAmbushes;var A=p.ApproachRoute;Vector3 spot=A[0];for(int i=A.Length-1;i>=0;i--)if(Vector3.Distance(A[i],p.Door.position)>14){spot=A[i];break;}
    d.Player.SmokePlaceWalker(spot);t=Time.time+6;while(d.Horror.ReturnAmbushes==before&&Time.time<t)yield return null;t=Time.time+4;while(d.Audio.ChaseLevel<.05f&&Time.time<t)yield return null;
    Require(d.Horror.ReturnAmbushes==before+1&&d.Audio.ChaseLevel>=.05f,"Bell's ambush runs with the chase score ("+d.Audio.ChaseLevel.ToString("F2")+")");d.Horror.ResetEncounter();}
   // -- stairs: run at Correll's steps on the diagonal and you go up them (no invisible wall)
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(0);var st=p.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name.Contains("Stairs"));Require(st!=null,"Correll's porch steps");var sb=st.bounds;
    // the way down the steps: the horizontal axis along which the treads drop the most
    Vector3 down=Vector3.forward;Vector3 lowEnd=sb.center,highEnd=sb.center;float best=-1;
    foreach(var ax in new[]{Vector3.right,Vector3.forward}){float ext=Mathf.Abs(Vector3.Dot(sb.extents,ax))-.12f;var e1=sb.center+ax*ext;var e2=sb.center-ax*ext;
     float h1=Physics.Raycast(new Vector3(e1.x,sb.max.y+1,e1.z),Vector3.down,out var r1,sb.size.y+3,~((1<<9)|(1<<10)),QueryTriggerInteraction.Ignore)?r1.point.y:sb.min.y;float h2=Physics.Raycast(new Vector3(e2.x,sb.max.y+1,e2.z),Vector3.down,out var r2,sb.size.y+3,~((1<<9)|(1<<10)),QueryTriggerInteraction.Ignore)?r2.point.y:sb.min.y;
     if(Mathf.Abs(h1-h2)>best){best=Mathf.Abs(h1-h2);lowEnd=h1<h2?e1:e2;highEnd=h1<h2?e2:e1;down=(h1<h2?ax:-ax);}}
    var side=Vector3.Cross(Vector3.up,down);var start=lowEnd+down*1.8f+side*1.5f;start.y=sb.min.y+.1f;var topAim=new Vector3(highEnd.x,sb.max.y,highEnd.z);
    d.Player.SmokePlaceWalker(start);yield return new WaitForSeconds(.3f);float y0=d.Scene.Walker.transform.position.y;float t=Time.time+4f;
    while(Time.time<t&&d.Scene.Walker.transform.position.y<sb.max.y-.15f){d.Player.SmokeFace(topAim);d.Player.SmokeSprint=true;d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;
    string block="nothing";var wp=d.Scene.Walker.transform.position;foreach(var hh in new[]{.15f,.4f,.9f})if(Physics.Raycast(wp+Vector3.up*hh,d.Scene.Walker.transform.forward,out var bh,.8f,~((1<<9)|(1<<10)),QueryTriggerInteraction.Ignore)&&!(bh.collider is CharacterController)){block=bh.collider.name+" at "+hh+" m (normal "+bh.normal+")";break;}yield return Shot("v23-stairs-diagonal");
    Require(d.Scene.Walker.transform.position.y>=sb.max.y-.2f,"Running at Correll's steps on the diagonal takes you up them (rose "+(d.Scene.Walker.transform.position.y-y0).ToString("F2")+" m of "+(sb.max.y-y0).ToString("F2")+"; in front: "+block+")");}
  }

  IEnumerator V22(){
   // -- the door behind you: Harrow, night one. Knock, step out, pull it shut, find it shut, open it again.
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(3);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);
    yield return Face(p.KnockPoint.position);d.Attempt(3,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;yield return new WaitForSeconds(.5f);
    Require(d.AccessGranted(3)&&d.Life.DoorOpenDegrees(3)>60,"Harrow unlatched and open");
    var step=p.OpeningCentre-p.Inward*1.6f;d.Player.SmokePlaceWalker(step);yield return new WaitForSeconds(.3f);yield return Face(p.OpeningCentre+Vector3.up*1.2f);yield return null;
    Require(d.NearbyLeaf()==3&&!d.CanEnterCar,"Close-the-door offered on Harrow's step");yield return Shot("v22-close-door-prompt");
    yield return Face(d.Scene.View.transform.position+(d.Scene.View.transform.position-p.OpeningCentre));Require(d.NearbyLeaf()<0,"No door prompt facing away");
    yield return Face(p.OpeningCentre+Vector3.up*1.2f);Require(d.ToggleDoor(3),"Pull the door shut");yield return new WaitForSeconds(1.6f);
    Require(d.Life.DoorOpenDegrees(3)<2&&d.ShutByPlayer(3),"Harrow's door shut behind you ("+d.Life.DoorOpenDegrees(3).ToString("F0")+" deg)");
    float until=Time.time+1.5f;while(Time.time<until){d.Player.SmokeFace(p.OpeningCentre+Vector3.up*1.2f);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    Require(Vector3.Dot(d.Scene.Walker.transform.position-p.OpeningCentre,-p.Inward)>.15f,"A shut door keeps you out");
    yield return Face(p.OpeningCentre+Vector3.up*1.4f);yield return null;Require(d.NearbyLeaf()==3,"Open-the-door offered right up against the shut door ("+Vector3.Dot(d.Scene.Walker.transform.position-p.OpeningCentre,-p.Inward).ToString("F2")+" m out)");
    d.Player.SmokePlaceWalker(step);yield return new WaitForSeconds(.3f);yield return Face(p.OpeningCentre+Vector3.up*1.2f);yield return null;
    Require(d.NearbyLeaf()==3&&d.Guide.Direction=="OPEN THE DOOR","Open-the-door offered on a door you shut ('"+d.Guide.Direction+"')");
    Require(d.ToggleDoor(3),"Open it again");yield return new WaitForSeconds(1.5f);Require(d.Life.DoorOpenDegrees(3)>60&&!d.ShutByPlayer(3),"Harrow's door open again for the papers");}
   // -- Bell, night two: shut his door yourself and the return ambush still bangs it open behind you.
   {d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(4);var o=Outward(p);
    d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);d.Attempt(4,ServiceResult.Served);float t=Time.time+15;while(d.Busy&&Time.time<t)yield return null;yield return new WaitForSeconds(.4f);
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);yield return Face(p.DeliveryPoint.position);d.Attempt(4,ServiceResult.LeftAtDoor);t=Time.time+4;while(d.Busy&&Time.time<t)yield return null;
    Require(d.ResultAt(4)==ServiceResult.LeftAtDoor,"Papers left at Bell's on night two");int before=d.Horror.ReturnAmbushes;
    d.Player.SmokePlaceWalker(p.OpeningCentre-p.Inward*1.6f);yield return new WaitForSeconds(2.3f);yield return Face(p.OpeningCentre+Vector3.up*1.2f);yield return null;
    Require(d.ToggleDoor(4),"Pull Bell's door shut");yield return new WaitForSeconds(1.4f);
    var A=p.ApproachRoute;Vector3 spot=A[0];for(int i=A.Length-1;i>=0;i--)if(Vector3.Distance(A[i],p.Door.position)>14){spot=A[i];break;}
    d.Player.SmokePlaceWalker(spot);float t3=Time.time+4;while(d.Horror.ReturnAmbushes==before&&Time.time<t3)yield return null;yield return new WaitForSeconds(.4f);
    Require(d.Horror.ReturnAmbushes==before+1&&d.Horror.Active&&d.Life.DoorOpenDegrees(4)>60,"Bell's door bangs open behind you even after you shut it");d.Horror.ResetEncounter();}
   // -- the car keeps to the road and the drive pull-offs
   {d.BeginShift(0);d.PaperOpen=false;yield return new WaitForSeconds(.3f);var r=d.Scene.Route;var a=r[8].position;var along=FlatV(r[9].position-a).normalized;var side=Vector3.Cross(Vector3.up,along);
    d.Player.TeleportCar(a+Vector3.up*.3f,Quaternion.LookRotation(side));d.Player.StartEngine();yield return new WaitForSeconds(1.2f);int kerb=d.Player.KerbContacts;int hits=d.Audio.CollisionsPlayed;
    float until=Time.time+3;while(Time.time<until){d.Player.SmokeThrottle=1;yield return null;}d.Player.SmokeThrottle=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.8f);d.Player.SmokeBrake=false;
    float lateral=Vector3.Dot(d.Scene.Car.position-a,side);Require(d.Player.KerbContacts>kerb&&d.Player.OnCorridor&&lateral<4.6f&&d.Audio.CollisionsPlayed==hits,"Driving at the verge stops at the road's edge, no crash ("+lateral.ToString("F1")+" m from the centre)");
    // ...and from there, full lock swings the nose round along the edge (the start of a three-point turn)
    float yaw0=d.Scene.Car.eulerAngles.y;hits=d.Audio.CollisionsPlayed;until=Time.time+5;while(Time.time<until){d.Player.SmokeThrottle=1;d.Player.SmokeSteering=1;yield return null;}d.Player.SmokeThrottle=0;d.Player.SmokeSteering=0;
    float turned=Mathf.Abs(Mathf.DeltaAngle(yaw0,d.Scene.Car.eulerAngles.y));Require(turned>40&&d.Player.OnCorridor&&d.Audio.CollisionsPlayed==hits,"Nose to the kerb, full lock turns the car round along it ("+turned.ToString("F0")+" degrees in 5 s)");
    // V24: an invisible wall a car length into the drive - the car pulls off the road and stops there; the rest is on foot
    var p=d.Property(3);d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));d.Player.StartEngine();yield return new WaitForSeconds(1.2f);bool said=false;
    var R=p.ApproachRoute;var footEnd=R[R.Length-1];until=Time.time+16;float stuck=0;Vector3 lastCar=d.Scene.Car.position;int kerbAtGate=d.Player.KerbContacts;
    while(Time.time<until){var c=d.Scene.Car.position;int ni=0;float nd=1e9f;for(int i=0;i<R.Length;i++){float dd=Vector3.Distance(FlatV(R[i]),FlatV(c));if(dd<nd){nd=dd;ni=i;}}
     var tgt=R[Mathf.Min(R.Length-1,ni+3)];var fw=FlatV(d.Scene.Car.forward);var to=FlatV(tgt-c);d.Player.SmokeSteering=Mathf.Clamp(Vector3.SignedAngle(fw,to,Vector3.up)/28f,-1,1);d.Player.SmokeThrottle=d.Player.Speed<5?.8f:.1f;
     if(d.Notice==ServiceScript.ParkAndWalk)said=true;stuck=Vector3.Distance(c,lastCar)<.02f?stuck+Time.deltaTime:0;lastCar=c;if(stuck>1.2f)break;yield return null;}
    d.Player.SmokeThrottle=0;d.Player.SmokeSteering=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.8f);d.Player.SmokeBrake=false;
    float upDrive=Vector3.Distance(FlatV(d.Scene.Car.position),FlatV(p.Gate.position));float toFoot=Vector3.Distance(FlatV(d.Scene.Car.position),FlatV(footEnd));
    Require(upDrive>2.5f&&upDrive<7f&&toFoot>25f&&d.Player.OnCorridor&&d.Player.KerbContacts>kerbAtGate,"Harrow's drive: full throttle up it, the car stops at the wall by the road ("+upDrive.ToString("F1")+" m past the gate, "+toFoot.ToString("F0")+" m left to walk to the steps, said '"+said+"')");yield return Shot("v24-car-drive-wall");
    {string reaches="";bool allShort=true;for(int i=0;i<6;i++){float rch=d.Player.Roads.ReachOf(i),wl=d.Player.Roads.WalkLeftOf(i);reaches+=$" p{i} {rch:F1} up/{wl:F0} to walk";if(rch>ServiceRoadCorridor.PullOff+.01f||rch<=0||wl<ServiceRoadCorridor.MinWalk-.05f)allShort=false;}
     Require(allShort,"Every drive's wall is a pull-off by the road, never the house (m up each drive / least walk from the bonnet:"+reaches+")");}
    // Route 9's drive is only 8 m: drive straight at the cabin and the bonnet stops well short of its steps
    {d.BeginShift(2);d.PaperOpen=false;yield return null;yield return null;var q=d.Property(2);var RQ=q.ApproachRoute;var steps=RQ[RQ.Length-1];
     d.Player.TeleportCar(q.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(steps-q.Gate.position)));d.Player.StartEngine();yield return new WaitForSeconds(1.2f);
     int k0=d.Player.KerbContacts;float u2=Time.time+9,st=0;var lc=d.Scene.Car.position;
     while(Time.time<u2){var c=d.Scene.Car.position;var to=FlatV(steps-c);d.Player.SmokeSteering=Mathf.Clamp(Vector3.SignedAngle(FlatV(d.Scene.Car.forward),to,Vector3.up)/28f,-1,1);d.Player.SmokeThrottle=d.Player.Speed<4?.8f:.1f;
      st=Vector3.Distance(c,lc)<.02f?st+Time.deltaTime:0;lc=c;if(st>1.2f)break;yield return null;}
     d.Player.SmokeThrottle=0;d.Player.SmokeSteering=0;d.Player.SmokeBrake=true;yield return new WaitForSeconds(.6f);d.Player.SmokeBrake=false;
     float nose=FlatV(steps-(d.Scene.Car.position+d.Scene.Car.forward*1.85f)).magnitude;
     Require(d.Player.KerbContacts>k0&&nose>=5f,$"Route 9: driving straight at the cabin, the bonnet stops {nose:F1} m short of its steps (wall {d.Player.Roads.ReachOf(2):F1} m up the drive)");yield return Shot("v24-route9-wall");
     d.BeginShift(0);d.PaperOpen=false;yield return null;}
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));d.Player.StartEngine();yield return new WaitForSeconds(1.2f);float peak=0;
    until=Time.time+3;while(Time.time<until){d.Player.SmokeThrottle=-1;peak=Mathf.Max(peak,d.Player.Speed);yield return null;}d.Player.SmokeThrottle=0;
    Require(peak>3f,"Reversing out of a pull-off reaches escape speed ("+peak.ToString("F1")+" m/s)");}
   // -- stamina: a sprint runs out; winded is a laboured run; breath comes back; no backwards sprint
   {d.BeginShift(0);d.PaperOpen=false;var start=d.Scene.Depot.position+Vector3.up*.1f;d.Player.SmokePlaceWalker(start);yield return null;d.Player.SmokeFace(start+Vector3.forward*60);yield return null;
    Require(d.Player.Stamina>.99f&&!d.Player.Winded,"Full of breath on foot");
    d.Player.SmokeSprint=true;d.Player.SmokeWalk=Vector2.up;yield return new WaitForSeconds(3f);
    Require(d.Player.Sprinting&&d.Player.Stamina<.75f&&d.Player.HorizontalSpeed>5f,"Sprinting spends breath ("+d.Player.Stamina.ToString("F2")+" left at "+d.Player.HorizontalSpeed.ToString("F1")+" m/s)");
    float u=Time.time+5;while(Time.time<u&&!d.Player.Winded){d.Player.SmokeFace(d.Scene.Walker.transform.position+Vector3.forward*20);yield return null;}Require(d.Player.Winded,"A sprint runs out after about six seconds");yield return new WaitForSeconds(.4f);
    Require(d.Player.HorizontalSpeed>3.5f&&d.Player.HorizontalSpeed<4.2f&&!d.Player.Sprinting,"Out of breath, Shift is a stagger, barely past a walk (V27) ("+d.Player.HorizontalSpeed.ToString("F1")+" m/s)");
    d.Player.SmokeSprint=false;d.Player.SmokeWalk=Vector2.zero;yield return new WaitForSeconds(1.7f);Require(!d.Player.Winded&&d.Player.Stamina>=.3f,"Breath comes back standing still ("+d.Player.Stamina.ToString("F2")+")");
    float s0=d.Player.Stamina;d.Player.SmokeSprint=true;yield return new WaitForSeconds(1f);Require(d.Player.Stamina>=s0-.005f,"Holding Shift standing still costs nothing");
    d.Player.SmokeWalk=Vector2.down;yield return new WaitForSeconds(.6f);Require(d.Player.HorizontalSpeed<3.5f,"No sprinting backwards ("+d.Player.HorizontalSpeed.ToString("F1")+" m/s)");d.Player.SmokeWalk=Vector2.zero;d.Player.SmokeSprint=false;}
   // -- the Morrow flight on night two: running gets you to the car; walking does not
   foreach(bool sprint in new[]{true,false}){
    d.BeginShift(1);d.PaperOpen=false;foreach(var i in new[]{0,3,1,4})d.Docket.Find(e=>e.Property==i).Result=ServiceResult.Served;var p=d.Property(5);var o=Outward(p);
    d.Player.TeleportCar(p.Gate.position+Vector3.up*.3f,Quaternion.LookRotation(FlatV(p.Gate.forward)));yield return new WaitForSeconds(.3f);
    d.Life.OpenDoor(p,true);yield return new WaitForSeconds(.8f); // as after the latch gives
    d.Player.SmokePlaceWalker(p.TableApproach.position);yield return new WaitForSeconds(.3f);d.Horror.Begin(5);yield return new WaitForSeconds(1.5f);float t0=Time.time;
    yield return Sprint(p.Door.position+o*1.8f,sprint,30,()=>d.Horror.Caught);
    var car=d.Scene.Car;yield return Sprint(car.position-car.right*2.2f,sprint,45,()=>d.Horror.Caught||d.CanEnterCar);
    float gap=d.Horror.Agent?Vector3.Distance(d.Horror.Agent.transform.position,d.Scene.Walker.transform.position):-1;
    if(sprint){Require(!d.Horror.Caught&&d.CanEnterCar,$"Running from Morrow's reaches the car ({Time.time-t0:F1} s, creature {gap:F1} m behind, winded {d.Player.WindedCount} times)");d.Player.EnterCar();yield return null;Require(d.Horror.Phase==PursuitPhase.Escaped,"Escaped in the car");}
    else{bool reachedCar=!d.Horror.Caught&&d.CanEnterCar;Require(d.Horror.Caught&&!reachedCar,$"Walking away from it gets you caught before the car ({Time.time-t0:F1} s, reached the car {reachedCar})");}
    d.Horror.ResetEncounter();yield return new WaitForSeconds(.3f);}
   // -- Rex charges on night one; "Rex, hush" quiets him; only two barks on night two
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(0);var A=p.ApproachRoute;yield return new WaitForSeconds(.3f);Require(d.Life.Mode==ServiceLife.DogMode.Home,"Rex at home before you come");
    d.Player.SmokePlaceWalker(A[8]);yield return null;bool left=false,far=false,inside=false,porch=false;float farthest=0,firstMove=-1,startT=Time.time;string modes="";int escortFrames=0,escortInView=0;
    for(int i=9;i<A.Length;i++){var c=A[i];float tt=Time.time+8;while(Vector2.Distance(new Vector2(d.Scene.Walker.transform.position.x,d.Scene.Walker.transform.position.z),new Vector2(c.x,c.z))>.4f&&Time.time<tt){d.Player.SmokeFace(c);d.Player.SmokeWalk=Vector2.up;
      if(d.Life.Mode!=ServiceLife.DogMode.Home){if(!left)firstMove=Time.time-startT;left=true;}if(d.Life.Mode==ServiceLife.DogMode.Escort){/* V28: his back (he is a big shepherd since V27), not his belly - at 2.5 m his middle sits on the frame's bottom edge */var dv=d.Scene.View.WorldToViewportPoint(d.Life.DogPosition+Vector3.up*.55f);escortFrames++;if(dv.z>0&&dv.x>.1f&&dv.x<.9f&&dv.y>0&&dv.y<1)escortInView++;if(escortFrames%15==1)File.AppendAllText(Path.Combine(dir,"rex.txt"),$"{Time.time:F2} walker {d.Scene.Walker.transform.position} wfwd {d.Scene.Walker.transform.forward} vfwd {d.Scene.View.transform.forward} dog {d.Life.DogPosition} vp {dv}"+System.Environment.NewLine);}if(!modes.EndsWith(d.Life.Mode.ToString()))modes+=" "+d.Life.Mode;farthest=Mathf.Max(farthest,Vector3.Distance(d.Life.DogPosition,d.Life.DogHome));if(Vector3.Distance(d.Life.DogPosition,d.Life.DogHome)>8)far=true;if(OnBuilding(d.Life.DogPosition))inside=porch=true;yield return null;}
     if(i==16)yield return Shot("v22-rex-escort");}
    d.Player.SmokeWalk=Vector2.zero;
    Require(escortFrames>0&&escortInView>escortFrames*.6f,$"Rex runs in front of you up the drive, in view {escortInView} of {escortFrames} escort frames (steps refused: ground {d.Life.BlockedBy[0]} indoors {d.Life.BlockedBy[1]} high {d.Life.BlockedBy[2]} jump {d.Life.BlockedBy[3]} navmesh {d.Life.BlockedBy[4]}, travel {d.Life.DogTravel:F1} m)");
    {var dl=d.Life.DogPosition;var stand=dl+FlatV(d.Scene.Walker.transform.position-dl).normalized*3f;d.Player.SmokePlaceWalker(stand);yield return new WaitForSeconds(.2f);yield return Face(dl+Vector3.up*.35f);yield return new WaitForSeconds(.3f);
     Require(d.Life.DogSeen,"Rex's model renders when you look at him ("+d.Life.Mode+" at "+d.Life.DogPosition+")");yield return Shot("v22-rex-look");}
    Require(left&&far,$"Rex charges out to meet you on Correll's drive (modes{modes}, first move {firstMove:F1} s, farthest {farthest:F1} m from his spot, home {d.Life.DogHome}, door {p.Door.position})");Require(d.Life.ClosestApproach>=1.3f,/* he keeps ~1.5 m; a sprint at him closes to ~1.4 before his step aside */"Rex keeps his distance ("+d.Life.ClosestApproach.ToString("F1")+" m at closest, cornered steps "+d.Life.Cornered+")");
    Require(!inside&&!porch,$"Rex never gets into the house or onto the porch (inside {inside}, porch {porch})");Require(d.Life.Barks>=3,"Rex barks the whole way ("+d.Life.Barks+")");
    d.Player.SmokePlaceWalker(p.Door.position+Outward(p)*1.6f);float tp=Time.time+3;while(Time.time<tp){if(!modes.EndsWith(d.Life.Mode.ToString()))modes+=" "+d.Life.Mode;if(OnBuilding(d.Life.DogPosition))inside=porch=true;yield return null;}
    Require(modes.Contains("Porch"),"Rex goes to the foot of the steps when you reach the door (modes"+modes+")");Require(!inside,"Rex never stands on the porch, the steps or the house");yield return Shot("v22-rex-porch");
    yield return Face(p.KnockPoint.position);Require(d.NearbyKnockDoor()==0,"Knock at Correll's with Rex at the steps");d.Attempt(0,ServiceResult.Served);float tw=Time.time+12;while(!(d.Dialogue&&d.Dialogue.Active)&&Time.time<tw){if(OnBuilding(d.Life.DogPosition))inside=true;yield return null;}yield return new WaitForSeconds(.5f);Require(!inside,"...nor while you knock");
    Require(d.Life.Mode==ServiceLife.DogMode.Hushed&&!d.Audio.DogPlaying,$"'Rex, hush' quiets him (mode {d.Life.Mode}, barking {d.Audio.DogPlaying}, talking {(d.Dialogue&&d.Dialogue.Active)})");float te=Time.time+45;while(d.Busy&&Time.time<te)yield return null;Require(d.ResultAt(0)==ServiceResult.Served,"Walter served with Rex about");
    d.BeginShift(1);d.PaperOpen=false;yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(A[8]);yield return null;
    for(int i=9;i<A.Length-2;i++){var c=A[i];float tt=Time.time+8;while(Vector2.Distance(new Vector2(d.Scene.Walker.transform.position.x,d.Scene.Walker.transform.position.z),new Vector2(c.x,c.z))>.4f&&Time.time<tt){d.Player.SmokeFace(c);d.Player.SmokeWalk=Vector2.up;yield return null;}}
    d.Player.SmokeWalk=Vector2.zero;yield return new WaitForSeconds(2f);Require(d.Life.Barks>=1&&d.Life.Barks<=2,"Night two: \"he only barked twice\" ("+d.Life.Barks+")");}
   // -- night one at Vale: something at the end of the upstairs hall
   // first the way a player goes: in at the front door, up the stairs and along to the study, looking where you walk
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(1);yield return new WaitForSeconds(.3f);d.Player.SmokePlaceWalker(p.OpeningCentre+p.Inward*1.4f);yield return new WaitForSeconds(.3f);
    yield return Sprint(p.TableApproach.position,false,40,()=>d.Omens.ValeStage>0);d.Player.SmokeWalk=Vector2.zero;
    Require(d.Omens.ValeStage>0&&d.Scene.Entity.activeSelf,"Night one, walking in and up to Vale's study: something steps out at the end of the upstairs hall");
    var seenAt=d.Scene.View.transform.position;float te=Time.time+9;while(d.Omens.ValeStage>0&&Time.time<te)yield return null;
    Require(d.Omens.ValeStage==0&&d.Omens.ValeGlimpses==1&&!d.Scene.Entity.activeSelf,"...and backs away out of sight ("+Vector3.Distance(seenAt,d.Omens.ValeTo).ToString("F1")+" m away)");
    Require(d.Omens.PeekHold>=2.9f,"V25: ...after holding there, watching you, "+d.Omens.PeekHold.ToString("F1")+" s ("+(d.Omens.ValePeeked?"peeking round the door frame":"stepped out")+") - not a one-frame glitch");}
   {Vector3 eyeSpot=Vector3.zero,E=Vector3.zero;bool found=false;
    for(int attempt=0;attempt<3;attempt++){
     d.BeginShift(attempt==2?1:0);d.PaperOpen=false;var p=d.Property(1);yield return new WaitForSeconds(.3f);
     if(!found){var path=new NavMeshPath();NavMesh.SamplePosition(p.Door.position,out var a,2,NavMesh.AllAreas);NavMesh.SamplePosition(p.TableApproach.position,out var b,2,NavMesh.AllAreas);NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path);
      for(int i=1;i<path.corners.Length&&!found;i++)for(float k=0;k<1&&!found;k+=.1f){var at=Vector3.Lerp(path.corners[i-1],path.corners[i],k);if(at.y<p.Door.position.y+2.8f)continue;var eye=at+Vector3.up*1.65f;
       if(ServiceOmens.ValePoints(p,eye,out var e,out _,d.Scene.Walker.transform)){float dist=Vector3.Distance(eye,e);if(dist>6&&dist<15&&ServiceInteraction.Clear(eye,e+Vector3.up*1.4f,null,d.Scene.Walker.transform)){eyeSpot=at;E=e;found=true;}}}}
     Require(found,"A spot upstairs at Vale with the end of the hall in sight");
     d.Player.SmokePlaceWalker(eyeSpot);yield return new WaitForSeconds(.2f);yield return Face(E+Vector3.up*1.2f);float tw=Time.time+3;while(d.Omens.ValeStage==0&&Time.time<tw){d.Player.SmokeLook(Mathf.Atan2(E.x-d.Scene.View.transform.position.x,E.z-d.Scene.View.transform.position.z)*Mathf.Rad2Deg,0);yield return null;}
     if(attempt==2){Require(d.Omens.ValeStage==0&&!d.Scene.Entity.activeSelf,"No hall glimpse on night two");break;}
     Require(d.Omens.ValeStage>0&&d.Scene.Entity.activeSelf&&d.Horror.Phase==PursuitPhase.Dormant,"Night one: something steps out at the end of Vale's upstairs hall (no chase)");
     if(attempt==0){yield return new WaitForSeconds(1.8f);yield return Shot("v22-vale-glimpse");float te=Time.time+8;while(d.Omens.ValeStage>0&&Time.time<te)yield return null;
      var ag=d.Scene.Entity.GetComponent<NavMeshAgent>();Require(d.Omens.ValeStage==0&&!d.Scene.Entity.activeSelf&&ag&&ag.enabled&&d.Omens.ValeGlimpses==1,"...it backs away out of sight, once");
      yield return Face(E+Vector3.up*1.2f);yield return new WaitForSeconds(3f);Require(d.Omens.ValeGlimpses==1&&d.Omens.ValeStage==0,"...and does not come back");}
     else{var at=d.Scene.Entity.transform.position;d.Player.SmokePlaceWalker(at+FlatV(d.Scene.Walker.transform.position-at).normalized*3f);float tr=Time.time+1.6f;while(d.Omens.ValeStage>0&&Time.time<tr)yield return null;
      Require(d.Omens.ValeStage==0&&!d.Scene.Entity.activeSelf,"Rush it and it is gone at once");}}}
   d.Player.SmokeSprint=false;d.Player.SmokeWalk=Vector2.zero;
  }
  // ---- V21: doorstep choreography, gestures, time cards, dread, grass foley, dice, parked-car body.
  IEnumerator V21(){
   var res=FindAnyObjectByType<ServiceResidents>();var hands=d.Scene.View.GetComponentInChildren<ServiceHands>();
   foreach(var c in new[]{"Knock","Give","Place","Push","Torch"})Require(hands.Rig.GetClip(c)!=null,"Hands have a "+c+" gesture");
   Require(hands.Envelope&&hands.EnvelopeGive,"Papers rigged to the left hand");
   foreach(int index in new[]{0,4}){
    d.BeginShift(0);d.PaperOpen=false;var p=d.Property(index);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);
    yield return Face(p.KnockPoint.position);res.ResetClearance();int g0=hands.Gestures;
    d.Attempt(index,ServiceResult.Served);bool sawInDoorway=false;float until=Time.time+40;while(d.Busy&&Time.time<until){if(res.InDoorway(index))sawInDoorway=true;yield return null;}yield return new WaitForSeconds(1);
    Require(d.ResultAt(index)==ServiceResult.Served,"Served in person at "+index);
    Require(sawInDoorway,"Resident steps up into the doorway at "+index);
    Require(res.LastClearance>0,"The door leaf never passes through the resident at "+index+" (closest "+res.LastClearance.ToString("F2")+" m)");
    Require(hands.Gestures-g0>=2,"Knock and hand-over gestures played at "+index+" ("+(hands.Gestures-g0)+")");
    Require(!res.Answering(index),"Resident gone once the door is shut at "+index);}
   // a night-one stranger's door: the knock, a beat of silence, then the hand pushes the door as the latch gives
   {d.BeginShift(0);d.PaperOpen=false;var p=d.Property(3);var o=Outward(p);d.Player.SmokePlaceWalker(p.Door.position+o*1.6f);yield return new WaitForSeconds(.4f);yield return Face(p.KnockPoint.position);
    d.Attempt(3,ServiceResult.Served);float t0=Time.time;float until=t0+20;string heard="";while(d.Busy&&Time.time<until){if(!string.IsNullOrEmpty(d.Notice)&&!heard.Contains(d.Notice))heard+=d.Notice+"|";yield return null;}
    Require(heard.Contains(ServiceScript.NoAnswer),"The 'no answer' line is shown before the latch gives");Require(Time.time-t0>3,"A beat of silence before the door gives ("+(Time.time-t0).ToString("F1")+" s)");Require(hands.Current=="Push"||hands.Gestures>0,"Hand pushes the door");}
   // time cards
   {var tc=d.Timecard;Require(tc!=null,"Time cards installed");tc.NightEnd();yield return null;Require(tc.Blocking&&d.InputBlocked,"A time card blocks input while it is up");float until=Time.time+12;while(tc.CardUp&&Time.time<until)yield return null;
    Require(!tc.CardUp&&!tc.Blocking,"The time card types, holds and fades ("+tc.LastCard+")");Require(tc.LastCard.EndsWith("AM")||tc.LastCard.EndsWith("PM"),"The card reads as a time ("+tc.LastCard+")");
    Require(ServiceTimecard.Time12(new DateTime(1998,10,2,1,40,0))=="1:40 AM","Clock format reads like 1:40 AM");
    // the corner stamp and the card text sit on the screen (the V21 tour caught the stamp 340 px off the left edge)
    tc.Stamp("77 LATIGO TRAIL","10:14 PM");yield return new WaitForSeconds(1.2f);var corners=new Vector3[4];tc.StampRect.GetWorldCorners(corners);
    Require(corners[0].x>=0&&corners[0].y>=0&&corners[2].x<=Screen.width&&corners[2].y<=Screen.height&&corners[0].x<Screen.width*.2f&&corners[0].y<Screen.height*.25f,"Arrival stamp sits in the bottom-left corner of the screen ("+corners[0]+")");
    {float ui=Mathf.Min(Screen.width/1280f,Screen.height/720f),subBottom=Screen.height*.5f-(646-360)*ui;Require(corners[1].y<=subBottom+1f,"Arrival stamp sits below the subtitle band, so a long line cannot run into it (stamp top "+corners[1].y.ToString("F0")+", subtitles end "+subBottom.ToString("F0")+")");}
    tc.CardRect.GetWorldCorners(corners);var mid=(corners[0]+corners[2])*.5f;Require(Mathf.Abs(mid.x-Screen.width*.5f)<Screen.width*.1f&&Mathf.Abs(mid.y-Screen.height*.5f)<Screen.height*.2f,"Card time is centred on the screen ("+mid+")");}
   // dread: a pursuit tears the tape, and it heals afterwards
   {d.BeginShift(1);d.PaperOpen=false;var p=d.Property(5);d.Player.SmokePlaceWalker(p.TableApproach.position);yield return null;d.Horror.Begin(5);yield return new WaitForSeconds(4);
    Require(d.Dread.GlitchLevel>.05f&&ServiceCamcorder.Glitch>.05f,"A pursuit damages the picture (glitch "+d.Dread.GlitchLevel.ToString("F2")+", threat "+d.Dread.Threat.ToString("F2")+")");
    d.Horror.ResetEncounter();yield return new WaitForSeconds(3.5f);Require(ServiceCamcorder.Glitch<.25f,"The picture recovers after the pursuit (glitch "+ServiceCamcorder.Glitch.ToString("F2")+")");}
   // grass foley
   {Require(d.Foliage&&d.Foliage.Clumps>1500,"Grass and brush indexed for footsteps ("+(d.Foliage?d.Foliage.Clumps:0)+")");
    var grass=d.Scene.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name.StartsWith("Grass_Tall")&&r.bounds.size.y>.3f);Require(grass&&d.Foliage.Depth(grass.bounds.center)>0,"Standing in grass registers");}
   // fuzzy dice swing with the car
   {var dice=d.Scene.GetComponentInChildren<ServiceDice>(true);Require(dice&&dice.Pivots!=null&&dice.Pivots.Length==2,"Fuzzy dice hang from the mirror");
    d.BeginShift(0);d.PaperOpen=false;yield return new WaitForSeconds(.3f);d.Player.StartEngine();yield return new WaitForSeconds(1.2f);float peak=0;float until=Time.time+2.5f;while(Time.time<until){d.Player.SmokeThrottle=1;peak=Mathf.Max(peak,dice.Swing);yield return null;}
    until=Time.time+1.5f;while(Time.time<until){d.Player.SmokeThrottle=0;d.Player.SmokeBrake=true;peak=Mathf.Max(peak,dice.Swing);yield return null;}d.Player.SmokeBrake=false;
    Require(peak>2,"The dice swing when the car pulls away and brakes ("+peak.ToString("F1")+" deg)");
    // the dashboard spill dims as the head turns to a side window (it lit the near sleeve into a flat sheet)
    var spill=d.Scene.Car.GetComponentsInChildren<Light>(true).FirstOrDefault(l=>l.name=="Dashboard ambient spill");
    if(spill){d.Player.SmokeLook(0,4);yield return new WaitForSeconds(.3f);float ahead=spill.intensity;d.Player.SmokeLook(70,4);yield return new WaitForSeconds(.3f);float side=spill.intensity;d.Player.SmokeLook(0,4);yield return new WaitForSeconds(.2f);
     Require(ahead>0&&side<ahead*.3f&&Mathf.Abs(spill.intensity-ahead)<.001f,"Dash spill dims looking out of the side window ("+ahead.ToString("F3")+" -> "+side.ToString("F3")+")");}
    else Require(false,"Dashboard spill light present");}
   // grass under the car is laid flat while you sit in it, and stands again when the car moves off
   {d.BeginShift(0);d.PaperOpen=false;yield return new WaitForSeconds(.3f);
    var grass=d.Scene.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&r.name.StartsWith("Grass_")&&r.bounds.size.y>.4f&&d.Scene.Properties.All(h=>Vector3.Distance(h.Door.position,r.bounds.center)>40)).OrderBy(r=>Vector3.Distance(r.bounds.center,d.Scene.Car.position)).FirstOrDefault();
    if(grass){var spot=grass.bounds.center;spot.y=grass.bounds.min.y+.3f;d.Player.TeleportCar(spot,d.Scene.Car.rotation);yield return new WaitForSeconds(.4f);
     Require(d.Player.InCar&&!grass.enabled&&d.Foliage.Flattened>0,"Grass under the car is not drawn through the cabin ("+d.Foliage.Flattened+" laid flat)");
     d.Player.TeleportCar(spot+d.Scene.Car.forward*14+Vector3.up*.3f,d.Scene.Car.rotation);yield return new WaitForSeconds(.4f);
     Require(grass.enabled,"Grass stands again once the car has moved off");}
    else Require(false,"Found roadside grass for the cabin test");}
   // the parked car's body stops the walker (not only a capsule at its centre)
   {d.BeginShift(0);d.PaperOpen=false;var car=d.Scene.Car;d.Player.SmokePlaceWalker(car.position+car.forward*4.2f);yield return null;d.Player.SmokeFace(car.position);float until=Time.time+2.5f;while(Time.time<until){d.Player.SmokeFace(car.position);d.Player.SmokeWalk=Vector2.up;yield return null;}d.Player.SmokeWalk=Vector2.zero;
    var rel=car.InverseTransformPoint(d.Scene.Walker.transform.position);Require(Mathf.Abs(rel.z)>1.95f,"Walking into the parked car stops at the bumper ("+Mathf.Abs(rel.z).ToString("F2")+" m from its centre)");}
  }
 }
}
