using UnityEngine;
namespace ServiceGameV2 {
 // V20 slow burn (the proposal: "something feels off before you can explain why"). Night one has no monsters, only
 // things a tired process server could explain away:
 //  - Harrow Lodge's porch light goes out behind you once the papers are down,
 //  - someone walks about upstairs at Vale House while you are inside (night two: a door slams up there),
 //  - a radio is playing static somewhere in Morrow House, and is off when you reach the room,
 //  - on the drive back to the depot, a figure stands at the treeline in the headlights, and then doesn't.
 // Night two the fog rolls in as the docket empties; night three it is thicker still.
 public sealed class ServiceOmens:MonoBehaviour {
  ServiceDirector d;AudioSource radio;bool porchDone,wasAtHarrow,upstairsSaid,radioDone,radioHeard,treelineDone,fogSaid;float insideVale,glimpseUntil,glimpseSaidAt=-1,fogNow;int upstairsBeats;Vector3 glimpseAt;
  public int Fired {get;private set;} // for the regression test
  // V22: the Vale hall glimpse (night one)
  public int ValeStage {get;private set;} public int ValeGlimpses {get;private set;} public Vector3 ValeFrom=>valeH; public Vector3 ValeTo=>valeE;
  bool valeDone;float valeDur=2.2f,valeT,valeSaidAt=-1,valeCheck,valeSeenFor;Vector3 valeE,valeH,valeBase;GameObject valeBody;
  public void Initialize(ServiceDirector director){d=director;}
  public void ResetForShift(){StopAllCoroutines();KeyOff();Focusing=false;brakeLook=null;if(brakeOwns)EndBrake();if(d&&d.Player)d.Player.FovPull=0;brakeDone=false;brakePeak=0;System.Array.Clear(passed,0,6);passes=0;
   if(glimpseUntil>0&&d.Scene.Entity){var ag=d.Scene.Entity.GetComponent<UnityEngine.AI.NavMeshAgent>();if(ag)ag.enabled=true;}
   if(ValeStage>0)EndVale(false);valeDone=false;ValeStage=0;ValeGlimpses=0;valeUpFor=valeClearFor=0;valeCreaked=false;valeSaidAt=-1;valeSeenFor=0;
   foreach(var l in killed)if(l)l.enabled=true;killed.Clear();foreach(var h in FindObjectsByType<ServiceHearth>(FindObjectsInactive.Include,FindObjectsSortMode.None))h.Relight();doorBeatHouse=-1;doorBeatAt=-1;doorBeatDone=false;DoorBeatRunning=false;
   wasAtHarrow=porchDone=upstairsSaid=radioDone=radioHeard=treelineDone=fogSaid=false;insideVale=0;upstairsBeats=0;glimpseUntil=0;glimpseSaidAt=-1;Fired=0;fogNow=RenderSettings.fogDensity;
   if(radio)radio.Stop();
   if(d.NightIndex==0){var p=d.Property(5);var clip=Resources.Load<AudioClip>("Audio/V5/static/static_1");if(clip){if(!radio){var g=new GameObject("Morrow radio (static)");radio=g.AddComponent<AudioSource>();}
     radio.transform.position=(p.SoundPoint?p.SoundPoint.position:p.InteriorBounds.center)+Vector3.up*.2f;radio.clip=clip;radio.loop=true;radio.spatialBlend=1;radio.rolloffMode=AudioRolloffMode.Linear;radio.minDistance=1.5f;radio.maxDistance=16;radio.volume=.32f;radio.dopplerLevel=0;radio.Play();}}
  }
  // V30 (frame review: the line said a lamp came on while the lights went out, out of sight behind you): you look back
  // at his house - and the porch light goes out while you are looking at it
  public bool Focusing {get;private set;} public int PorchOuts {get;private set;}
  System.Collections.IEnumerator PorchOut(ServiceProperty p,bool say){PorchOuts++;var at=Vector3.Lerp(p.PorchLight?p.PorchLight.transform.position:p.Door.position+Vector3.up*2.2f,p.Door.position+Vector3.up*1.6f,.5f);
   bool look=false;if(!(d.IsSmoke&&!d.IsTour)&&!d.Player.InCar)for(float w=0;w<3f&&!(look=d.FreeToLook);w+=Time.deltaTime)yield return null;if(look){d.Hold(true);Focusing=true;} /* V30 r37 */
   float t=0;while(look&&t<2f&&(t<.75f||!d.Player.OnTarget(at,6f))){t+=Time.deltaTime;d.Player.ScareLook(at,ServicePlayer.EaseBlend(t,4f));yield return null;}
   if(p.PorchLight)p.PorchLight.enabled=false;if(p.WindowLight)p.WindowLight.enabled=false;d.Audio.HorrorAt("woodstress",p.Door.position,.18f);
   t=0;while(look&&t<1.3f){t+=Time.deltaTime;d.Player.ScareLook(at,1-Mathf.Exp(-Time.deltaTime*5f));yield return null;}
   if(look){Focusing=false;d.Hold(false);}{float w=0;while(w<8f&&!string.IsNullOrEmpty(d.Notice)){w+=Time.deltaTime;yield return null;}}if((say||look)&&string.IsNullOrEmpty(d.Notice)&&!d.Horror.Active)d.Say(ServiceScript.LightsOut);}
  public int ValeLooks {get;private set;} /* V30 r37 */
  System.Collections.IEnumerator ValeLook(Vector3 at){d.Hold(true);Focusing=true;ValeLooks++;float t=0;while(t<1.4f&&ValeStage==2&&d.Phase==ServicePhase.Playing&&!d.Horror.Active){t+=Time.deltaTime;d.Player.ScareLook(at,1-Mathf.Exp(-Time.deltaTime*5f));yield return null;}Focusing=false;d.Hold(false);}
  bool Quiet=>string.IsNullOrEmpty(d.Notice)&&!d.Busy&&!d.Horror.Active&&!(d.Dialogue&&d.Dialogue.Active);
  bool Inside(int i){var p=d.Property(i);return p.InteriorBounds.Contains(d.Scene.Walker.transform.position+Vector3.up*.9f);}
  readonly bool[] passed=new bool[6];int passes;public int PassOuts {get;private set;} public static bool PassInTests;
  void PassServed(){if(d.NightIndex<1||!d.Player.InCar||d.Player.Speed<5f||d.Horror.Active||d.Horror.Caught||(d.Walter&&d.Walter.Chasing)||(d.Audio&&d.Audio.Hush)||passes>=(d.NightIndex==1?1:2)||!d.Vehicle)return;
   if(d.IsSmoke&&!d.IsTour&&!PassInTests)return;var car=d.Scene.Car;
   foreach(var p in d.Scene.Properties){if(!p||p.Index==2||passed[p.Index]||!p.Mailbox)continue;
    bool done=d.NightIndex==1?(d.ResultAt(p.Index)!=ServiceResult.Pending&&!(p.Index==0&&d.CorrellBranch)):(p.Index==3||p.Index==4);if(!done)continue;
    var to=p.Mailbox.position-car.position;to.y=0;if(to.magnitude>14f||Vector3.Dot(car.forward,to)<0)continue;
    passed[p.Index]=true;passes++;Fired++;PassOuts++;StartCoroutine(PassRun(p));return;}}
  System.Collections.IEnumerator PassRun(ServiceProperty p){d.Vehicle.Brownout(.63f);yield return new WaitForSeconds(.35f);
   foreach(var l in new[]{p.PorchLight,p.WindowLight})if(l&&l.enabled){l.enabled=false;killed.Add(l);}}
  // V30 (road pass): once on night two (and three), braking hard on the road - in the red of the brake lights, in the
  // mirror, something stands in the road behind you. Let off the brake and it is gone. Never in the main view.
  bool brakeDone,brakeOwns,brakeGlanced;public int MirrorGlances {get;private set;}float brakePeak,brakeAt;Vector3 brakeCar;Coroutine brakeLook;public int BrakeFigures {get;private set;} public bool BrakeShowing=>brakeOwns;public static bool BrakeInTests;
  void BrakeFigure(){var ent=d.Scene.Entity;var pl=d.Player;var car=d.Scene.Car;if(!ent||!d.Vehicle||!car)return;
   if(brakeOwns){bool late=Time.time-brakeAt>BrakeHold;var mv=car.position-brakeCar;bool held=pl.Braking||pl.Throttle<-.1f;
    if(!pl.InCar||!held||late||mv.magnitude>4f||Vector3.Dot(mv,-car.forward)>.5f||d.Horror.Active||d.Horror.Caught){if(late&&pl.InCar)d.Vehicle.Brownout(.3f);EndBrake();return;}
    if(!brakeGlanced&&brakeLook==null&&pl.Speed<1f){brakeGlanced=true;brakeLook=StartCoroutine(MirrorGlance());}return;}
   brakePeak=pl.Braking?Mathf.Max(brakePeak,pl.Speed):pl.Speed;
   if(brakeDone||d.NightIndex<1||!pl.InCar||!pl.Braking||brakePeak<=6f||pl.Speed>=2.5f||(d.IsSmoke&&!d.IsTour&&!BrakeInTests))return;
   if(d.NightIndex==1){int n=0;foreach(var e in d.Docket)if(e.Result!=ServiceResult.Pending)n++;if(n<2)return;}else if(d.ResultAt(1)==ServiceResult.Pending)return;
   var h=d.Horror;if((h.Phase!=PursuitPhase.Dormant&&h.Phase!=PursuitPhase.Escaped)||h.ReturnArmed||h.Active||h.Caught||ValeStage>0||glimpseUntil>0||(d.Blink&&d.Blink.Running)||(d.Walter&&d.Walter.Chasing)||(d.Scenes&&d.Scenes.OutsideShowing)||ent.activeSelf)return;
   if(d.Scene.Depot&&ServiceInteraction.InDepot(car.position,d.Scene.Depot.position))return;
   brakePeak=0;var at=car.position-car.forward*(d.NightIndex==1?FarBack:NearBack);
   if(Physics.Raycast(at+Vector3.up*1.6f,Vector3.down,out var hit,5f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(car))at.y=hit.point.y;
   else if(UnityEngine.AI.NavMesh.SamplePosition(at,out var nh,2f,UnityEngine.AI.NavMesh.AllAreas))at=nh.position;
   var mc=d.Vehicle.MirrorCamera;if(!mc)return;var head=at+Vector3.up*1.55f;var vp=mc.WorldToViewportPoint(head);
   if(vp.z<=.5f||vp.x<.15f||vp.x>.85f||vp.y<.1f||vp.y>.95f||!ServiceInteraction.Clear(mc.transform.position,head,null,car))return;
   int last=-1;foreach(var e in d.Docket)if(e.Result!=ServiceResult.Pending)last=e.Property;var lp=last>=0?d.Property(last):null;
   int v=Mathf.Clamp(lp?lp.CreatureVariant:0,0,d.Scene.EntityVariants!=null?Mathf.Max(0,d.Scene.EntityVariants.Length-1):0);
   var agent=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;
   if(d.Scene.EntityVariants!=null)for(int i=0;i<d.Scene.EntityVariants.Length;i++)d.Scene.EntityVariants[i].SetActive(i==v);
   var face=car.position-at;face.y=0;ent.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face.sqrMagnitude>.01f?face:-car.forward));ent.SetActive(true);
   foreach(var a in ent.GetComponentsInChildren<Animator>())if(a&&a.isActiveAndEnabled)a.SetBool("Moving",false);Play(ent,"Watching",.1f);
   brakeOwns=brakeDone=true;brakeAt=Time.time;brakeCar=car.position;BrakeFigures++;Fired++;brakeGlanced=false;d.Audio.MonsterFootstep(at);
   {float sag=(d.NightIndex>=2?NearSag:1f)*(v==3?1f:PaleSag);if(sag<.95f){d.Vehicle.BrakeLampSag=sag;d.Vehicle.Brownout(.25f);}}} /* right behind the car the lamps would burn it out: they sag as it arrives */
  public static float GlanceFov=32f,NearSag=.34f,PaleSag=.45f,FarBack=7.5f,NearBack=5.2f,BrakeHold=7f,GlanceHold=2.6f;
  System.Collections.IEnumerator MirrorGlance(){Focusing=true;MirrorGlances++;float t=0;d.Player.FovPull=GlanceFov;
   while(t<GlanceHold&&brakeOwns&&d.Player.InCar&&d.Player.Speed<1f){t+=Time.deltaTime;d.Player.FocusOn(d.Vehicle.MirrorPoint,1f-Mathf.Exp(-Time.deltaTime*5f));yield return null;}d.Player.FovPull=0;Focusing=false;brakeLook=null;}
  void EndBrake(){if(!brakeOwns)return;brakeOwns=false;if(d.Vehicle)d.Vehicle.BrakeLampSag=1f;d.Player.FovPull=0;if(d.PaperOpen&&d.Scene.View)d.Scene.View.fieldOfView=68;if(brakeLook!=null){StopCoroutine(brakeLook);brakeLook=null;Focusing=false;}
   var ent=d.Scene.Entity;if(ent){ent.SetActive(false);var ag=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(ag)ag.enabled=true;}}
  void Update(){
   if(keyFadeStart>=0f&&glimpseLight){float q=(Time.time-keyFadeStart)/keyFadeDur;if(q>=1f){glimpseLight.enabled=false;keyFadeStart=-1f;}else glimpseLight.intensity=keyFadeFrom*(1f-q);} /* V30 r37c: the key fades */if(!d||d.Phase!=ServicePhase.Playing)return;var walker=d.Scene.Walker.transform.position;PassServed();BrakeFigure();
   if(d.NightIndex==0){
    DoorBeat();
    // Harrow: the porch light goes out behind you
    if(Vector3.Distance(walker,d.Property(3).Door.position)<8)wasAtHarrow=true;
    if(!porchDone&&wasAtHarrow&&d.ResultAt(3)!=ServiceResult.Pending){var p=d.Property(3);if(!d.Player.InCar&&Vector3.Distance(walker,p.Door.position)>14){porchDone=true;Fired++;StartCoroutine(PorchOut(p,Quiet));}}
    // Vale: footsteps upstairs, and then something at the end of the hall
    Upstairs(false);
    ValeHall();
    // Morrow: the radio in another room, off by the time you get there
    if(radio&&!radioDone){if(Inside(5))radioHeard=true;if(radioHeard&&(Vector3.Distance(walker,radio.transform.position)<5||d.ResultAt(5)!=ServiceResult.Pending)){radioDone=true;Fired++;radio.Stop();if(Quiet)d.Say(ServiceScript.OmenRadio);}}
    // The drive home: a figure at the treeline
    Treeline();
   }else if(d.NightIndex==1){Upstairs(true);Fog(.031f,.047f);}
   else Fog(.035f,.052f);
  }
  // V23 night one: shut a served house's door behind you and a few steps on it creaks, swings open on its own and the
  // lights go out room by room toward the door, the porch light last. Once a night, at the first house you shut yourself.
  readonly System.Collections.Generic.List<Light> killed=new System.Collections.Generic.List<Light>();int doorBeatHouse=-1;float doorBeatAt=-1;bool doorBeatDone;
  public int DoorBeats {get;private set;}public bool DoorBeatRunning {get;private set;}public int DoorBeatHouse=>doorBeatHouse;
  void DoorBeat(){
   if(doorBeatDone)return;var walker=d.Scene.Walker.transform.position;
   if(doorBeatHouse<0){foreach(int i in new[]{3,1,5})if(d.ShutByPlayer(i)&&d.ResultAt(i)!=ServiceResult.Pending){doorBeatHouse=i;doorBeatAt=-1;break;}if(doorBeatHouse<0)return;}
   var p=d.Property(doorBeatHouse);if(!d.ShutByPlayer(doorBeatHouse)){doorBeatHouse=-1;return;}
   var flat=walker-p.Door.position;flat.y=0;float dist=flat.magnitude;
   if(d.Player.InCar||dist<5f||dist>34f||ServiceLife.Indoors(p,walker)||d.Busy||d.Horror.Active||d.Horror.Caught||(d.Dialogue&&d.Dialogue.Active)){if(dist<5f)doorBeatAt=-1;return;}
   if(doorBeatAt<0){doorBeatAt=Time.time+Random.Range(1.1f,2.2f);return;}
   if(Time.time<doorBeatAt)return;
   doorBeatDone=true;DoorBeats++;Fired++;if(doorBeatHouse==3)porchDone=true;StartCoroutine(DoorBeatRun(p));}
  bool doorLightsDone;public int DoorBeatLooks {get;private set;} /* V30 r37b */
   System.Collections.IEnumerator DoorBeatLook(ServiceProperty p){d.Hold(true);Focusing=true;DoorBeatLooks++;var at=p.OpeningCentre+Vector3.up*1.3f;float t=0,after=0;while(t<7f&&after<.7f&&d.Phase==ServicePhase.Playing&&!d.Horror.Active){t+=Time.deltaTime;if(doorLightsDone)after+=Time.deltaTime;d.Player.ScareLook(at,ServicePlayer.EaseBlend(t,3f),26f,4f);yield return null;}Focusing=false;d.Hold(false);}
   System.Collections.IEnumerator DoorBeatRun(ServiceProperty p){
   DoorBeatRunning=true;doorLightsDone=false;if(d.FreeToLook)StartCoroutine(DoorBeatLook(p));if(d.Audio)d.Audio.Quiet(3f,.7f);
   d.Audio.HorrorAt("woodstress",p.Door.position+Vector3.up,.6f);yield return new WaitForSeconds(.45f);
   d.DoorOpenedByItself(p.Index);if(d.Life)d.Life.OpenDoor(p,true,false,2.8f);if(d.Dread)d.Dread.Pulse(.35f);
   yield return new WaitForSeconds(1.6f);
   var lights=new System.Collections.Generic.List<Light>();foreach(var l in p.GetComponentsInChildren<Light>())if(l.enabled&&l!=p.PorchLight)lights.Add(l);
   lights.Sort((a,b)=>Vector3.Distance(b.transform.position,p.Door.position).CompareTo(Vector3.Distance(a.transform.position,p.Door.position)));
   if(p.PorchLight&&p.PorchLight.enabled)lights.Add(p.PorchLight);
   foreach(var l in lights){if(!l)continue;l.enabled=false;killed.Add(l);d.Audio.HorrorAt("lightsout",l.transform.position,.22f);yield return new WaitForSeconds(Random.Range(.28f,.5f));}
   doorLightsDone=true;foreach(var h in p.GetComponentsInChildren<ServiceHearth>())h.Snuff();
   yield return new WaitForSeconds(.9f);if(Quiet)d.Say(ServiceScript.OmenDoorOpened);DoorBeatRunning=false;}
  void Upstairs(bool hard){
   if(d.ResultAt(1)!=ServiceResult.Pending&&upstairsBeats>=2)return;
   if(!Inside(1)){return;}insideVale+=Time.deltaTime;var p=d.Property(1);var above=(p.SoundPoint?p.SoundPoint.position:p.InteriorBounds.center)+Vector3.up*3.2f;
   if(upstairsBeats==0&&insideVale>3.5f){upstairsBeats=1;d.Audio.HorrorAt(hard?"doorslam":"taps",above,hard?.5f:.24f);}
   if(upstairsBeats==1&&insideVale>6.5f){upstairsBeats=2;Fired++;d.Audio.HorrorAt("woodstress",above,.26f);if(!upstairsSaid&&Quiet){upstairsSaid=true;d.Say(hard?ServiceScript.OmenUpstairsNight2:ServiceScript.OmenUpstairs);}}
  }
  void Fog(float from,float to){
   int total=0,done=0;foreach(var e in d.Docket){total++;if(e.Result!=ServiceResult.Pending)done++;}float k=total>0?(float)done/total:0;
   float want=Mathf.Lerp(from,to,Mathf.SmoothStep(0,1,k));fogNow=Mathf.MoveTowards(fogNow<=0?from:fogNow,want,Time.deltaTime*.0008f);RenderSettings.fogDensity=fogNow;
   if(!fogSaid&&k>0&&d.Player.InCar&&Quiet&&d.NightIndex==1){fogSaid=true;Fired++;d.Say(ServiceScript.OmenFog);}
  }
  void Treeline(){
   var ent=d.Scene.Entity;if(treelineDone||!ent)return;var car=d.Scene.Car;
   // a glimpse already showing ends the moment the player is out of the car (it is never there when you go to look)
   if(glimpseUntil>0&&(!d.Player.InCar||d.Horror.Active||d.Horror.Caught)){EndGlimpse();return;}
   if(!d.AllResolved||!d.Player.InCar||d.Horror.Active||d.Horror.Caught||d.Horror.Lingering)return;
   if(glimpseUntil<=0){
    if(d.Player.Speed<4||d.Scene.Route==null||d.Scene.Route.Length<4)return;
    // heading back toward the depot, in the woods between the houses
    var start=d.Scene.Route[0].position;float fromDepot=Vector3.Distance(car.position,start);if(fromDepot<110||fromDepot>300)return;
    if(Vector3.Dot(car.forward,(start-car.position).normalized)<.4f)return;
    var ahead=car.position+car.forward*24;var right=Vector3.Cross(Vector3.up,car.forward).normalized;var at=ahead-right*7f;crossTo=ahead+right*8f; /* V30 (playtest): it runs across the road ahead, fast, instead of standing in it */ // at the lane edge, in the middle of the low beams, clear of the passenger mirror
    if(Physics.Raycast(at+Vector3.up*20,Vector3.down,out var hit,40,~0,QueryTriggerInteraction.Ignore))at.y=hit.point.y;if(Physics.Raycast(crossTo+Vector3.up*20,Vector3.down,out var hit2,40,~0,QueryTriggerInteraction.Ignore))crossTo.y=hit2.point.y;
    var agent=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;
    int rv=0;if(d.Scene.EntityVariants!=null){for(int i=0;i<d.Scene.EntityVariants.Length;i++)if(d.Scene.EntityVariants[i]&&d.Scene.EntityVariants[i].name.StartsWith("Demon")){rv=i;break;}for(int i=0;i<d.Scene.EntityVariants.Length;i++)d.Scene.EntityVariants[i].SetActive(i==rv);}RunnerVariant=rv; /* V30 r38: the runner is the Demon - it has a real run */
    var face=crossTo-at;face.y=0;ent.transform.SetPositionAndRotation(at,Quaternion.LookRotation(face));ent.SetActive(true);glimpseAt=at;crossFrom=at;crossStart=Time.time;glimpseUntil=Time.time+CrossTime;Fired++;KeyOn(ahead,rv>0?40f:0f);StartCoroutine(GlimpseFlash());
    foreach(var a in ent.GetComponentsInChildren<Animator>())if(a&&a.isActiveAndEnabled){a.SetBool("Moving",true);a.speed=rv>0?Mathf.Clamp(Vector3.Distance(at,crossTo)/CrossTime/4.8f,.8f,1.6f):1.7f;var run=a.HasState(0,Animator.StringToHash("Run"))?"Run":a.HasState(0,Animator.StringToHash("Pursuing"))?"Pursuing":null;if(run!=null)a.CrossFadeInFixedTime(run,.05f,0);}
    return;}
   // gone before you're level with it
   {float k=Mathf.Clamp01((Time.time-crossStart)/CrossTime);var pos=Vector3.Lerp(crossFrom,crossTo,k);ent.transform.position=pos;glimpseAt=pos;if(k<.65f)d.Player.ScareLook(pos+Vector3.up*1.3f,1-Mathf.Exp(-Time.deltaTime*6f));} /* V30 r35: the car stops dead and your eyes follow it across */
   if(Time.time>glimpseUntil||Vector3.Distance(car.position,glimpseAt)<13)EndGlimpse();
  }
  public int GlimpseFlashes {get;private set;}
  System.Collections.IEnumerator GlimpseFlash(){yield return new WaitForSeconds(.35f);if(glimpseUntil>0&&d.Storm&&d.Storm.FlashesEnabled&&!(d.Audio&&d.Audio.Hush)&&d.Player.InCar){GlimpseFlashes++;d.Storm.TriggerLightning();}}
  Vector3 crossFrom,crossTo;float crossStart;public static float CrossTime=2.2f; public int RunnerVariant {get;private set;} /* V30 r38: 2.2 s so the run cycle matches its speed (was 1.5 s, a slide) */
  Light glimpseLight;public static float GlimpseKey=22f; /* the treeline creature is pale: a touch is enough (100 made it glow) */
  public void KeyOn(Vector3 at,float k=0,Vector3 toward=default,float near=0f,Color tint=default){keyFadeStart=-1f;var car=d.Scene.Car;if(!glimpseLight){var go=new GameObject("V30 glimpse key light");go.transform.SetParent(transform,false);glimpseLight=go.AddComponent<Light>();glimpseLight.type=LightType.Spot;glimpseLight.color=new Color(1f,.91f,.73f);glimpseLight.range=9f;glimpseLight.spotAngle=36f;glimpseLight.innerSpotAngle=22f;glimpseLight.shadows=LightShadows.None;}
   var toCar=(toward!=Vector3.zero?toward:car.position)-at;toCar.y=0;var kd=toCar.normalized;var from=near>0f?at+kd*Mathf.Min(near,toCar.magnitude*.7f+.3f)+Vector3.Cross(Vector3.up,kd)*.8f+Vector3.up*2.3f:at+kd*Mathf.Min(5.5f,toCar.magnitude*.7f+.5f)+Vector3.up*.8f;glimpseLight.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at+Vector3.up*(near>0f?1.6f:1.3f)-from));glimpseLight.intensity=k>0?k:GlimpseKey;glimpseLight.color=tint.a>0f?tint:new Color(1f,.91f,.73f);glimpseLight.spotAngle=near>0f?50f:36f;glimpseLight.enabled=true;}
  float keyFadeStart=-1f,keyFadeDur=1f,keyFadeFrom;public void KeyFade(float dur){if(!glimpseLight||!glimpseLight.enabled){keyFadeStart=-1f;return;}keyFadeFrom=glimpseLight.intensity;keyFadeDur=Mathf.Max(.05f,dur);keyFadeStart=Time.time;}
  public void KeyOff(){keyFadeStart=-1f;if(glimpseLight)glimpseLight.enabled=false;}
  void EndGlimpse(){KeyOff();var ent=d.Scene.Entity;if(ent){ent.SetActive(false);var agent=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=true;}treelineDone=true;glimpseUntil=0;glimpseSaidAt=Time.time+1.4f;}
  // ---- V22 Vale hall glimpse
  public void CancelGlimpses(){if(ValeStage>0)EndVale(false);if(brakeOwns){brakeOwns=false;if(d.Vehicle)d.Vehicle.BrakeLampSag=1f;d.Player.FovPull=0;}if(brakeLook!=null){StopCoroutine(brakeLook);brakeLook=null;Focusing=false;}}
  // Where it steps out to (E) and back to (H): 1.3 m along the walkable path from the room doorway (EntitySpawn) toward
  // the player, on the same floor; H a metre back inside the room. Shared with the editor probe (unity.sh Vale22).
  public static bool ValePoints(ServiceProperty p,Vector3 eye,out Vector3 E,out Vector3 H,Transform observer=null){
   E=H=p&&p.EntitySpawn?p.EntitySpawn.position:Vector3.zero;if(!p||!p.EntitySpawn)return false;var spawn=p.EntitySpawn.position;
   var path=new UnityEngine.AI.NavMeshPath();var foot=eye+Vector3.down*1.6f;
   if(!UnityEngine.AI.NavMesh.SamplePosition(spawn,out var s0,1f,UnityEngine.AI.NavMesh.AllAreas)||!UnityEngine.AI.NavMesh.SamplePosition(foot,out var s1,1.5f,UnityEngine.AI.NavMesh.AllAreas))return false;
   if(!UnityEngine.AI.NavMesh.CalculatePath(s0.position,s1.position,UnityEngine.AI.NavMesh.AllAreas,path)||path.corners.Length<2)return false;
   // it stands where you can see it: the first spot 1.3-4 m out of the end room along its way toward you with a clear
   // line to your eye (1.3 m alone left it behind the end room's door frame from the top of the stairs - V22 tour)
   E=Along(path.corners,1.3f);if(Mathf.Abs(E.y-s0.position.y)>.3f)return false;
   for(float need=1.3f;need<=4.01f;need+=.25f){var at=Along(path.corners,need);if(Mathf.Abs(at.y-s0.position.y)>.3f)break;if(ServiceInteraction.Clear(eye,at+Vector3.up*1.4f,null,observer)){E=at;break;}}
   var back=s0.position-E;back.y=0;H=back.sqrMagnitude>.01f?s0.position+back.normalized*1.0f:s0.position;
   if(UnityEngine.AI.NavMesh.SamplePosition(H,out var hs,.6f,UnityEngine.AI.NavMesh.AllAreas)&&Mathf.Abs(hs.position.y-s0.position.y)<.3f)H=hs.position;else H=s0.position;
   return true;}
  // V25: a spot in the doorway where its body is behind the frame and its near shoulder clears it, from this eye
  public static bool PeekPoint(ServiceProperty p,Vector3 eye,Vector3 towardYou,out Vector3 hidden,out Vector3 peek,out Vector3 side,Transform observer=null){
   hidden=peek=side=Vector3.zero;if(!p||!p.EntitySpawn)return false;var D=p.EntitySpawn.position;
   if(UnityEngine.AI.NavMesh.SamplePosition(D,out var ds,1f,UnityEngine.AI.NavMesh.AllAreas))D=ds.position;
   var f=towardYou;f.y=0;if(f.sqrMagnitude<.01f)return false;f.Normalize();var r=Vector3.Cross(Vector3.up,f);
   float best=9;bool found=false;
   foreach(float sgn in new[]{1f,-1f})for(float o=.2f;o<=1.1f;o+=.1f){var P=D-f*.25f+r*sgn*o;
     bool bodyHidden=!ServiceInteraction.Clear(eye,P+Vector3.up*1.25f,null,observer);
     var edge=P-r*sgn*.3f;bool edgeSeen=ServiceInteraction.Clear(eye,edge+Vector3.up*1.55f,null,observer);
     if(bodyHidden&&edgeSeen&&o<best){best=o;found=true;side=r*sgn;hidden=P+r*sgn*.35f;peek=P-r*sgn*.12f;}}
   return found;}
  static Vector3 Along(Vector3[] c,float need){var E=c[0];for(int i=1;i<c.Length;i++){var seg=c[i]-c[i-1];float len=seg.magnitude;if(len>=need)return c[i-1]+seg.normalized*need;need-=len;E=c[i];}return E;}
  void ValeHall(){
   var ent=d.Scene.Entity;var p=d.Property(1);if(!ent||!p)return;
   if(ValeStage>0){RunVale(ent,p);return;}
   // walking up the upstairs hall toward the study, the end of the hall is ahead of you (from the desk a shelf hides it)
   if(valeDone||glimpseUntil>0||Time.time<valeCheck)return;valeCheck=Time.time+.1f;
   var w=d.Scene.Walker.transform.position;var view=d.Scene.View;
   if(!Inside(1)||w.y<p.Door.position.y+2.8f||d.Player.InCar||d.Busy||d.NoteOpen>=0||d.PaperOpen||(d.Dialogue&&d.Dialogue.Active)||d.Horror.Active||d.Horror.Caught||(d.Horror.Phase!=PursuitPhase.Dormant&&d.Horror.Phase!=PursuitPhase.Escaped)){valeSeenFor=0;return;}
   valeUpFor+=.1f;if(!ValePoints(p,view.transform.position,out var E,out var H,d.Scene.Walker.transform)){valeSeenFor=0;return;}
   float dist=Vector3.Distance(view.transform.position,E);var vp=view.WorldToViewportPoint(E+Vector3.up*1.2f);
   // the hall's end only comes into sight once you are in the hall, turning off to the study - so anywhere well inside
   // the view counts, and a floorboard goes in the end room to make you look (from the stair head the corner hides it)
   bool inFrame=vp.z>0&&vp.x>.12f&&vp.x<.88f&&vp.y>.1f&&vp.y<.95f;bool clear=dist>=5f&&dist<=16f&&ServiceInteraction.Clear(view.transform.position,E+Vector3.up*1.4f,null,d.Scene.Walker.transform);
   valeClearFor=clear?valeClearFor+.1f:0;if(!valeCreaked&&(valeClearFor>.35f||valeUpFor>8f)){valeCreaked=true;d.Audio.HorrorAt("woodstress",H+Vector3.up*.2f,.35f);}
   if(!clear||!inFrame){valeSeenFor=0;return;}
   valeSeenFor+=.1f;if(valeSeenFor<.25f)return;
   // step out
   var agent=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=false;
   int v=Mathf.Clamp(p.CreatureVariant,0,d.Scene.EntityVariants!=null?d.Scene.EntityVariants.Length-1:0);
   if(d.Scene.EntityVariants!=null)for(int i=0;i<d.Scene.EntityVariants.Length;i++)d.Scene.EntityVariants[i].SetActive(i==v);
   valePeek=PeekPoint(p,view.transform.position,E-(p.EntitySpawn?p.EntitySpawn.position:E),out var hid,out var pk,out _,d.Scene.Walker.transform);
   if(valePeek){valeH=hid;valeE=pk;valeWalk=1.3f;}else{valeE=E;valeH=H;valeWalk=Mathf.Clamp(Vector3.Distance(H,E)/1.4f,1.6f,3.4f);}
   valeBase=view.transform.position;var face=valeBase-valeH;face.y=0;ent.transform.SetPositionAndRotation(valeH,Quaternion.LookRotation(face.sqrMagnitude>.01f?face:Vector3.forward));ent.SetActive(true);
   valeBody=ent;ValeStage=1;valeT=Time.time;Play(ent,valePeek?"Watching":"Emerging",.2f);PeekHold=0;
  }
  float valeWalk=1.6f,valeUpFor,valeClearFor;bool valeCreaked;public bool ValeCreaked=>valeCreaked;
  bool valePeek;public bool ValePeeked=>valePeek;public float PeekHold {get;private set;} // seconds it held, leaning out, last time
  void RunVale(GameObject ent,ServiceProperty p){
   var view=d.Scene.View.transform;var w=d.Scene.Walker.transform.position;
   // gone at once if something else needs it, or you leave
   if(!ent.activeSelf||d.Horror.Active||d.Horror.Caught||d.Player.InCar||!Inside(1)){EndVale(false);return;}
   float t=Time.time-valeT;var at=ent.transform.position;float near=Vector3.Distance(new Vector3(w.x,at.y,w.z),at);
   bool rushed=valePeek?near<3f:(near<4.5f||(d.Player.Running&&near<9f));
   if(rushed&&ValeStage<3){ValeStage=3;valeT=Time.time-.0001f;valeE=at;valeDur=.9f;Play(ent,"Retreating",.15f);t=0;}
   else if(rushed&&ValeStage==3&&valeDur>.9f){valeE=at;valeT=Time.time-.0001f;valeDur=.9f;t=0;}
   var look=view.position-at;look.y=0;if(look.sqrMagnitude>.01f)ent.transform.rotation=Quaternion.RotateTowards(ent.transform.rotation,Quaternion.LookRotation(look),90*Time.deltaTime);
   if(ValeStage==1){float k=Mathf.Clamp01(t/valeWalk);ent.transform.position=Vector3.Lerp(valeH,valeE,Mathf.SmoothStep(0,1,k));if(k>=1){ValeStage=2;valeT=Time.time;Play(ent,"Watching",.25f);if(d.FreeToLook&&d.Player.LookableAt(valeE+Vector3.up*1.4f,110f,ent.transform))StartCoroutine(ValeLook(valeE+Vector3.up*1.4f));d.Audio.HorrorAt("breath",valeE+Vector3.up*1.4f,.2f);if(d.Dread)d.Dread.Pulse(.35f);}}
   else if(ValeStage==2){PeekHold=t;if(t>(valePeek?3.5f:3f)){ValeStage=3;valeT=Time.time;valeDur=valePeek?1.1f:Mathf.Max(2.2f,valeWalk*1.1f);if(!valePeek)Play(ent,"Retreating",.2f);}}
   else{float k=Mathf.Clamp01(t/valeDur);ent.transform.position=Vector3.Lerp(valeE,valeH,Mathf.SmoothStep(0,1,k));if(k>=1)EndVale(true);}
  }
  void EndVale(bool seen){
   var ent=valeBody?valeBody:d.Scene.Entity;
   if(ent){ent.SetActive(false);var agent=ent.GetComponent<UnityEngine.AI.NavMeshAgent>();if(agent)agent.enabled=true;}
   if(ValeStage>0&&seen){ValeGlimpses++;Fired++;d.Audio.HorrorAt("woodstress",valeH,.2f);valeSaidAt=Time.time+1.2f;}
   ValeStage=0;valeDone=true;valeBody=null;}
  static void Play(GameObject ent,string state,float fade){foreach(var a in ent.GetComponentsInChildren<Animator>())if(a&&a.isActiveAndEnabled&&a.HasState(0,Animator.StringToHash(state)))a.CrossFadeInFixedTime(state,fade);}
  void LateUpdate(){if(valeSaidAt>0&&Time.time>valeSaidAt&&Quiet){valeSaidAt=-1;d.Say(ServiceScript.OmenValeHall);}if(glimpseSaidAt>0&&Time.time>glimpseSaidAt&&Quiet){glimpseSaidAt=-1;d.Say(ServiceScript.OmenTreeline);}}
 }
}
