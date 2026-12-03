using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace ServiceGameV2 {
 // V25 playtest: "need it more insidious - like a person standing, then your character blinks" / "closing eyes and
 // opening to see her appear first, then disappear after blinking". In a few places your character blinks: the lids
 // close, and when they open someone is standing there - a woman (Renderpeople's Sophia, held nearly still), facing you.
 // A few seconds later you blink again and she is gone. Once a night each, where she can be seen:
 //   night one, Morrow's: at the desk when you come up to the landing
 //   night two, Bell's: in the hall between you and the front door once the papers are down
 //   night three, Route 9: at the roadside in the headlights
 public sealed class ServiceBlink:MonoBehaviour {
  ServiceDirector d;GameObject figure;Animator figureAnim;Canvas canvas;RectTransform top,bottom;float closed;bool running;public bool Running=>running;public bool Focusing {get;private set;} public Vector3 FocusPoint {get;private set;}
  readonly bool[] done=new bool[3];Vector3 bellSpot;bool bellSpotSet;float nextCheck;
  public int Blinks {get;private set;} public int Shows {get;private set;} public int LastSpot {get;private set;}=-1;
  public bool FigureShown=>figure&&figure.activeSelf;public Vector3 FigureAt=>figure?figure.transform.position:Vector3.zero;public float Closed=>closed;
  public static bool Force; // tests: a spot fires as soon as it can be seen
  public void Initialize(ServiceDirector director){d=director;
   var t=d.Scene.transform.Find("V25 apparition");figure=t?t.gameObject:null;if(figure){figure.SetActive(false);figureAnim=figure.GetComponentInChildren<Animator>(true);leg=figure.GetComponentInChildren<Animation>(true);if(leg){leg.cullingType=AnimationCullingType.AlwaysAnimate;leg.wrapMode=WrapMode.Loop;}}
   var go=new GameObject("V25 eyelids");go.transform.SetParent(transform,false);canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=480;
   var scaler=go.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
   top=Lid("Upper lid",go.transform,true);bottom=Lid("Lower lid",go.transform,false);Apply();}
  RectTransform Lid(string name,Transform parent,bool upper){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
   r.anchorMin=new Vector2(0,upper?1:0);r.anchorMax=new Vector2(1,upper?1:0);r.pivot=new Vector2(.5f,upper?1:0);r.sizeDelta=new Vector2(0,0);
   // a soft edge: the lid itself, and a fainter band ahead of it
   var img=r.gameObject.AddComponent<Image>();img.color=Color.black;img.raycastTarget=false;
   var edge=new GameObject("edge",typeof(RectTransform)).GetComponent<RectTransform>();edge.SetParent(r,false);edge.anchorMin=new Vector2(0,upper?0:1);edge.anchorMax=new Vector2(1,upper?0:1);edge.pivot=new Vector2(.5f,upper?1:0);edge.sizeDelta=new Vector2(0,46);
   var ei=edge.gameObject.AddComponent<Image>();ei.color=new Color(0,0,0,.55f);ei.raycastTarget=false;return r;}
  void Apply(){float h=Mathf.SmoothStep(0,1,closed)*372f;if(top)top.sizeDelta=new Vector2(0,h);if(bottom)bottom.sizeDelta=new Vector2(0,h);if(canvas)canvas.enabled=closed>.001f&&d&&d.Phase==ServicePhase.Playing;}
  void LateUpdate(){if(canvas&&d)canvas.enabled=closed>.001f&&d.Phase==ServicePhase.Playing; // never over the pause menu or a card
   // V27: her head hangs to one side
   if(figure&&figure.activeInHierarchy&&!(d.Scare&&d.Scare.Playing)){if(!tiltHead)tiltHead=ServiceJumpscare.HeadOf(figure.transform);/* V30 (r34, glitchy models): the tilt goes on the pose, never on itself - where the idle had not resampled the bone it piled up 26 deg a frame and spun her head */ if(tiltHead){if(tiltHead.localRotation==tiltSet)tiltHead.localRotation=tiltBase;tiltBase=tiltHead.localRotation;tiltHead.rotation=Quaternion.AngleAxis(26f,figure.transform.forward)*tiltHead.rotation;tiltSet=tiltHead.localRotation;}}}
  Transform tiltHead;Quaternion tiltBase,tiltSet;Animation leg;public Animation Legacy=>leg;public Transform FigureHead=>tiltHead; /* tests */
  // V27: close the lids, put her somewhere (or nowhere), open them
  public IEnumerator BlinkTo(Vector3 at,bool show,float closedFor=.1f){Blinks++;yield return Lids(1,.08f);
   if(show){var face=d.Scene.View.transform.position-at;face.y=0;figure.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face.sqrMagnitude>.01f?face.normalized:Vector3.forward));figure.SetActive(true);Pose(Random.Range(.2f,.6f),.06f);}
   else figure.SetActive(false);
   yield return new WaitForSeconds(closedFor);yield return Lids(0,.16f);if(show&&d.Dread)d.Dread.Pulse(.5f);}
  public static bool QuietInTests; // the base regression walk to each table keeps her away; her own tests do not set it
  public bool HasFigure=>figure;
  public float JuneSlide {get;private set;} public static float RoadKey=40f; /* V30 r35: Sofia is darker than the pale runner (22) */
  public void ResetForShift(){StopAllCoroutines();running=Focusing=false;if(d&&d.Omens)d.Omens.KeyOff();closed=0;Apply();System.Array.Clear(done,0,3);bellSpotSet=false;route9Done=route9SpotSet=false;if(figure)figure.SetActive(false);}
  void Pose(float at,float speed){if(figureAnim&&figureAnim.runtimeAnimatorController){figureAnim.Play(0,0,at);figureAnim.Update(0);figureAnim.speed=speed;}
   /* V30 (r34, glitchy models): the Sophia FBX is a Legacy rig, so her controller state has no motion and the Animator calls above do nothing. The legacy idle is what poses her: loop it, never cull it, hold the pose and sample it at once, so a stale or bind (T) pose is never drawn */
   if(leg&&leg.clip){var st=leg[leg.clip.name];if(st!=null){leg.cullingType=AnimationCullingType.AlwaysAnimate;st.wrapMode=WrapMode.Loop;leg.Play(leg.clip.name);st.normalizedTime=at;st.speed=speed;leg.Sample();}}}
  IEnumerator Lids(float to,float seconds){float from=closed;float t=0;while(t<seconds){t+=Time.deltaTime;closed=Mathf.Lerp(from,to,t/seconds);Apply();yield return null;}closed=to;Apply();}
  public IEnumerator Blink(float hold=.08f){Blinks++;yield return Lids(1,.09f);yield return new WaitForSeconds(hold);yield return Lids(0,.16f);}
  bool Calm=>d.Phase==ServicePhase.Playing&&!d.Busy&&!d.PaperOpen&&d.NoteOpen<0&&!(d.Dialogue&&d.Dialogue.Active)&&!d.Horror.Active&&!d.Horror.Caught&&!(d.Timecard&&d.Timecard.Blocking);
  bool Seen(Vector3 feet,float near,float far,bool legs=true){var cam=d.Scene.View;var head=feet+Vector3.up*1.5f;float dist=Vector3.Distance(cam.transform.position,head);if(dist<near||dist>far)return false;
   var vp=cam.WorldToViewportPoint(head);if(vp.z<=0||vp.x<.2f||vp.x>.8f||vp.y<.15f||vp.y>.95f)return false;
   return ServiceInteraction.Clear(cam.transform.position,head,null,d.Scene.Walker.transform)&&(!legs||ServiceInteraction.Clear(cam.transform.position,feet+Vector3.up*.6f,null,d.Scene.Walker.transform));}
  void Update(){
   if(!d||!figure||running||Time.time<nextCheck||!Calm||(d.IsSmoke&&QuietInTests))return;nextCheck=Time.time+.1f;
   var w=d.Scene.Walker.transform.position;
   // night one, Morrow's: at the desk as you come up to the landing (before the papers are down)
   if(!done[0]&&d.NightIndex==0&&d.ResultAt(5)==ServiceResult.Pending){var p=d.Property(5);if(p&&p.TableApproach&&ServiceLife.Indoors(p,w)&&w.y>p.TableApproach.position.y-.8f){var at=p.TableApproach.position;
     if(Seen(at,3.5f,12f)){done[0]=true;StartCoroutine(Show(0,at,3.2f,ServiceScript.ApparitionMorrow));return;}}}
   // night two, Bell's: in the hall between you and the front door once the papers are down
   if(!done[1]&&d.NightIndex==1&&d.ResultAt(4)!=ServiceResult.Pending){var p=d.Property(4);if(p&&ServiceLife.Indoors(p,w)){
     if(!bellSpotSet){bellSpotSet=HallSpot(p,w,out bellSpot);}
     if(bellSpotSet&&Seen(bellSpot,3.2f,11f)){done[1]=true;StartCoroutine(Show(1,bellSpot,2.8f,ServiceScript.ApparitionBell));return;}}}
   // V29: night three, the last house - June by the bed, the first time you are in and can see that end of the room;
   // your eyes are turned to her (a player who never looks that way still sees her) and he says who she is
   if(!route9Done&&d.NightIndex==2&&d.ResultAt(2)==ServiceResult.Pending){var p=d.Property(2);if(p&&ServiceLife.Indoors(p,w)&&ServiceLife.UnderRoof(w)){
     if(!route9SpotSet)route9SpotSet=Route9Spot(p,out route9Spot);
     if(route9SpotSet){var cam=d.Scene.View.transform.position;var head=route9Spot+Vector3.up*1.5f;float dd=Vector3.Distance(cam,head);
      if(dd>2.2f&&dd<8.5f&&InFullView(cam,route9Spot)){route9Done=true;StartCoroutine(Route9June(route9Spot));return;}}}}
   // night three, Route 9: at the roadside in the headlights
   if(!done[2]&&d.NightIndex==2&&d.Player.InCar&&d.Scene.LateRoad&&d.Scene.LateRoad.activeInHierarchy&&d.Scene.LateRoute!=null&&d.Scene.LateRoute.Length>5){
    var spot=RoadSpot();if(Seen(spot,12f,34f,false)){ // V29 (frame review): at up to 60 m she was a speck in the lights // from the road, the verge grass can hide her legs: her head and shoulders in the lights are enough
     done[2]=true;StartCoroutine(Show(2,spot,2.8f,ServiceScript.ApparitionRoad));}}
  }
  public Vector3 RoadSpot(){var a=d.Scene.LateRoute[4].position;var b=d.Scene.LateRoute[5].position;var f=b-a;f.y=0;f.Normalize();var spot=a+Vector3.Cross(Vector3.up,f)*3.6f;
   if(UnityEngine.AI.NavMesh.SamplePosition(spot,out var s,2f,UnityEngine.AI.NavMesh.AllAreas))spot=s.position;else{var tr=Terrain.activeTerrain;if(tr)spot.y=tr.SampleHeight(spot)+tr.transform.position.y;}return spot;}
  static string Blocker(Vector3 from,Vector3 to,Transform observer){var delta=to-from;foreach(var h in Physics.RaycastAll(from,delta.normalized,delta.magnitude-.04f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore).OrderBy(x=>x.distance)){if(observer&&(h.transform==observer||h.transform.IsChildOf(observer)))continue;if(h.distance<delta.magnitude-.12f)return h.collider.name+"@"+h.distance.ToString("F1")+" layer "+h.collider.gameObject.layer;}return "clear";}
  public string RoadDebug{get{if(!d||d.Scene.LateRoute==null||d.Scene.LateRoute.Length<6)return "no late route";var spot=RoadSpot();var cam=d.Scene.View;var head=spot+Vector3.up*1.5f;var vp=cam.WorldToViewportPoint(head);
   return $"spot {spot:F1} dist {Vector3.Distance(cam.transform.position,head):F1} vp ({vp.x:F2},{vp.y:F2},{vp.z:F1}) head {Blocker(cam.transform.position,head,d.Scene.Walker.transform)} legs {Blocker(cam.transform.position,spot+Vector3.up*.6f,d.Scene.Walker.transform)} done {done[2]} night {d.NightIndex} inCar {d.Player.InCar} calm {Calm}";}}
  // the hall spot: on the walkable way from where you stand to the front door, a little over half way and not on top of you
  public static bool HallSpot(ServiceProperty p,Vector3 from,out Vector3 spot){spot=Vector3.zero;var path=new UnityEngine.AI.NavMeshPath();
   if(!UnityEngine.AI.NavMesh.SamplePosition(from,out var a,1.5f,UnityEngine.AI.NavMesh.AllAreas)||!UnityEngine.AI.NavMesh.SamplePosition(p.Door.position+(p.InteriorBounds.center-p.Door.position).normalized*1.2f,out var b,2f,UnityEngine.AI.NavMesh.AllAreas))return false;
   if(!UnityEngine.AI.NavMesh.CalculatePath(a.position,b.position,UnityEngine.AI.NavMesh.AllAreas,path)||path.corners.Length<2)return false;
   float total=0;for(int i=1;i<path.corners.Length;i++)total+=Vector3.Distance(path.corners[i-1],path.corners[i]);if(total<4.5f)return false;
   float need=Mathf.Max(3.6f,total*.58f);for(int i=1;i<path.corners.Length;i++){float len=Vector3.Distance(path.corners[i-1],path.corners[i]);if(len>=need){spot=Vector3.Lerp(path.corners[i-1],path.corners[i],need/len);return true;}need-=len;}
   spot=path.corners[path.corners.Length-1];return true;}
  // V28 ("the girl could have a particular gesture or phrase that reminds us of our sister"): before each time she is
  // there, two soft taps - the way Sofia knocked on his door as a child - and the first time, a whisper: Sofia's words
  public int Taps {get;private set;}
  bool route9Done,route9SpotSet;Vector3 route9Spot;public int Route9Shows {get;private set;}
  // V29 (frame review): her head alone could be in sight past the edge of a wall, the rest of her behind it - she comes
  // only once all of her stands in the open: head, waist, and both sides at the chest
  public bool InFullView(Vector3 cam,Vector3 feet){var w=d.Scene.Walker.transform;var side=Vector3.Cross(Vector3.up,feet-cam);side.y=0;side=side.sqrMagnitude>.001f?side.normalized*.28f:Vector3.right*.28f;var chest=feet+Vector3.up*1.15f;
   return ServiceInteraction.Clear(cam,feet+Vector3.up*1.5f,null,w)&&ServiceInteraction.Clear(cam,feet+Vector3.up*.8f,null,w)&&ServiceInteraction.Clear(cam,chest+side,null,w)&&ServiceInteraction.Clear(cam,chest-side,null,w);}
  public Vector3 Route9At=>route9Spot;
  static bool Route9Spot(ServiceProperty p,out Vector3 spot){spot=Vector3.zero;var bed=p.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.StartsWith("bed \u2014 "));if(!bed)return false;
   var toward=p.InteriorBounds.center-bed.position;toward.y=0;var q=bed.position+(toward.sqrMagnitude>.01f?toward.normalized:Vector3.forward)*1.2f;
   if(!UnityEngine.AI.NavMesh.SamplePosition(q,out var h,1.4f,UnityEngine.AI.NavMesh.AllAreas))return false;spot=h.position;return true;}
  IEnumerator Route9June(Vector3 at){running=true;Shows++;LastSpot=3;Route9Shows++;d.Hold(true); // V29 (review): held from the first moment, so the papers cannot go down under her
   if(d.Story)d.Story.MusicBox(at+Vector3.up*1f,11f,.32f,"lullaby");yield return new WaitForSeconds(.9f);
   if(d.ResultAt(2)!=ServiceResult.Pending||(d.Scenes&&d.Scenes.FinaleRunning)){if(d.Story)d.Story.StopMusicBox();if(!(d.Scenes&&d.Scenes.FinaleRunning))d.Hold(false);running=false;yield break;}
   Blinks++;yield return Lids(1,.08f);{var jv=d.Scene.View.transform;var js=jv.right;js.y=0;js.Normalize();foreach(float o in new[]{0f,-.3f,.3f,-.6f,.6f,-.9f,.9f}){var c=at+js*o;if(o!=0f){if(!UnityEngine.AI.NavMesh.SamplePosition(c,out var jh,.4f,UnityEngine.AI.NavMesh.AllAreas))continue;c=jh.position;}bool clear=true;foreach(float sx in new[]{0f,-.35f,.35f})if(!ServiceInteraction.Clear(jv.position,c+Vector3.up*1f+js*sx,figure.transform,d.Scene.Walker.transform)){clear=false;break;}if(clear){at=c;route9Spot=c;JuneSlide=o;break;}}} /* V30 r37c */ /* V30 (r34, glitchy models): June no longer pops in with your eyes open - the swap is behind a blink, as at every other sighting */
   var face=d.Scene.View.transform.position-at;face.y=0;figure.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face.sqrMagnitude>.01f?face.normalized:Vector3.forward));figure.SetActive(true);
   Pose(.3f,.05f);yield return new WaitForSeconds(.1f);yield return Lids(0,.18f);
   d.Hold(true);var head=at+Vector3.up*1.05f;FocusPoint=head;Focusing=true;float t=0;while(t<1.7f){t+=Time.deltaTime;d.Player.ScareLook(head,1-Mathf.Exp(-Time.deltaTime*5f));yield return null;}
   {float w=0;while(w<1.5f&&!string.IsNullOrEmpty(d.Notice)){w+=Time.deltaTime;d.Player.ScareLook(head,1-Mathf.Exp(-Time.deltaTime*5f));yield return null;}} // V29 (review): a moment for the line already up
   if(d.Dread)d.Dread.Pulse(.5f);d.Say(ServiceScript.Route9June);if(d.Story)d.Story.Unlock("face");
   t=0;while(t<1.7f){t+=Time.deltaTime;d.Player.ScareLook(head,1-Mathf.Exp(-Time.deltaTime*5f));yield return null;}
   Focusing=false;Blinks++;yield return Lids(1,.08f);figure.SetActive(false);yield return new WaitForSeconds(.15f);yield return Lids(0,.2f);if(!(d.Scenes&&d.Scenes.FinaleRunning))d.Hold(false);running=false;}
  IEnumerator Show(int which,Vector3 at,float hold,string line){running=true;Shows++;LastSpot=which;if(d.Audio)d.Audio.Quiet(hold+2.5f,.8f);
   if(which!=2){d.Audio.HorrorAt("taps",at+Vector3.up*1.1f,.32f,1.08f);yield return new WaitForSeconds(.32f);d.Audio.HorrorAt("taps",at+Vector3.up*1.1f,.28f,1.12f);Taps++;yield return new WaitForSeconds(.5f);}
   yield return Lids(1,.09f);Blinks++;
   var face=d.Scene.View.transform.position-at;face.y=0;figure.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face.sqrMagnitude>.01f?face.normalized:Vector3.forward));figure.SetActive(true);
   if(d.Story){d.Story.MusicBox(at+Vector3.up*1.1f,which==2?5f:7f,which==2?.24f:.2f);if(which!=2)d.Story.Unlock("taps");} // V29: June's music box, where she stands
   // held in her idle, barely breathing - a person standing where no one should be
   Pose(Random.Range(.2f,.6f),.06f);
   yield return new WaitForSeconds(.1f);yield return Lids(0,.18f);if(d.Dread)d.Dread.Pulse(.45f);if(which==0)d.Narrate(ServiceScript.ApparitionWhisper);
   if(which==2){FocusPoint=at+Vector3.up*1.4f;Focusing=true;if(d.Omens)d.Omens.KeyOn(at,RoadKey);d.ClearNotice();} /* V30 r35: lit where the car stopped short of her */ // V29: from the car your eyes go to her (the road vision)
   float t=0;while(t<hold){t+=Time.deltaTime;if(which==2){d.Player.ScareLook(at+Vector3.up*1.4f,1-Mathf.Exp(-Time.deltaTime*4f),18f);if(t>=1.1f&&!string.IsNullOrEmpty(line)&&string.IsNullOrEmpty(d.Notice)){d.Say(line);line=null;}}var dd=d.Scene.View.transform.position-at;dd.y=0;if(dd.magnitude<2.6f)break;
    if(dd.sqrMagnitude>.01f)figure.transform.rotation=Quaternion.RotateTowards(figure.transform.rotation,Quaternion.LookRotation(dd.normalized),40*Time.deltaTime);yield return null;}
   if(which==2){Focusing=false;if(d.Omens)d.Omens.KeyOff();}
   // V27 ("the girl that appears is more funny than scary"; "she suddenly comes"): on foot she is nearer at each blink,
   // and then she is in your face - the jumpscare - and gone
   if(which!=2&&d.Scare){var cam=d.Scene.View.transform;var feet=d.Scene.Walker.transform.position;var near=Vector3.Lerp(at,feet,.55f);
    if(UnityEngine.AI.NavMesh.SamplePosition(near,out var nh,1.2f,UnityEngine.AI.NavMesh.AllAreas))near=nh.position;near.y=Mathf.Min(near.y,at.y+.5f);
    yield return BlinkTo(near,true);float t2=0;while(t2<.85f){t2+=Time.deltaTime;yield return null;}
    Blinks++;yield return Lids(1,.07f);d.Scare.Play(figure.transform,ServiceJumpscare.HeadOf(figure.transform),"scream",.97f,.5f,.14f,.42f);yield return Lids(0,.05f);
    float t3=0;while(d.Scare.Playing&&t3<2f){t3+=Time.deltaTime;yield return null;}figure.SetActive(false);}
   else{Blinks++;yield return Lids(1,.08f);figure.SetActive(false);yield return new WaitForSeconds(.12f);yield return Lids(0,.2f);}
   d.Audio.HorrorAt("woodstress",at+Vector3.up*.3f,.22f);
   yield return new WaitForSeconds(.9f);
   // V28b: wait for the line on screen to finish instead of dropping hers (the road one never showed under the odometer line)
   {float w=0;while(!string.IsNullOrEmpty(d.Notice)&&w<8f){w+=Time.deltaTime;yield return null;}}/* V28b (review): not over a newer beat - a chase, the freeze, a line still up */if(!string.IsNullOrEmpty(line)&&string.IsNullOrEmpty(d.Notice)&&!d.Horror.Active&&!d.Horror.Caught&&!d.Busy)d.Say(line);
   running=false;}
 }
}
