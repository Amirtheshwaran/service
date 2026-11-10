using UnityEngine;
namespace ServiceGameV2 {
 // V27 ("ambience sound will go a long way - rustling leaves, owl noises"; "with the apparitions you could add creepy
 // floorboards, or house noises"). Outside on foot: something moving through the dry leaves off in the dark, now and
 // then a far horn; a night bed under it. Inside a house: the boards - a step in the next room, a step overhead, a door
 // easing somewhere. More of it each night. Recorded sounds only (Nox Sound, Flooded Grounds, and great horned owls
 // recorded for xeno-canto). The owls call from up in the trees, on foot or in the car, and go quiet while something
 // is after you.
 public sealed class ServiceAmbience27:MonoBehaviour {
  ServiceDirector d;AudioSource bed;float nextOut,nextIn,nextHorn,nextOwl;int steps;Vector3 stepFrom;float stepAt;
  public int Rustles {get;private set;} public int HouseNoises {get;private set;} public int Owls {get;private set;}
  public void SmokeOwlNow(){nextOwl=0;}
  public void Initialize(ServiceDirector director){d=director;bed=gameObject.AddComponent<AudioSource>();bed.loop=true;bed.spatialBlend=0;bed.volume=0;bed.playOnAwake=false;var c=d.Audio.Pool("nightbed");if(c){bed.clip=c;bed.Play();}
   nextOut=Time.time+6;nextIn=Time.time+8;nextHorn=Time.time+80;nextOwl=Time.time+Random.Range(12f,22f);}
  // V30: once a night, walking back to the car from a finished house: steps behind you that stop one step after you do,
  // and nothing there when you look - leaves moving off further out
  bool echoDone;int echoNight=-1;float echoStill;public int EchoRuns {get;private set;} public static bool EchoInTests;
  void Echo(bool car,bool indoors,bool threat){var a=d.Audio;var pl=d.Player;var w=d.Scene.Walker.transform.position;
   if(echoNight!=d.NightIndex){echoNight=d.NightIndex;echoDone=false;a.EchoLeft=0;}
   if(d.IsSmoke&&!d.IsTour&&!EchoInTests)return; /* tests drive the steps themselves */
   if(a.EchoLeft>0){if(car||threat||indoors||d.Busy){a.EchoLeft=0;return;}
    if(pl.HorizontalSpeed<.2f){echoStill+=Time.deltaTime;if(echoStill>.35f){a.EchoLeft=0;a.EchoLast();}}else echoStill=0;
    var mv=d.Scene.Walker.velocity;mv.y=0;if(mv.sqrMagnitude>.04f&&Vector3.Dot(d.Scene.View.transform.forward,-mv.normalized)>.35f){a.EchoLeft=0;a.HorrorAt("leaves",w-mv.normalized*15f,.12f);}
    return;}
   if(echoDone||car||indoors||threat||d.Busy||!string.IsNullOrEmpty(d.Notice)||(d.Walter&&d.Walter.Chasing)||(d.Omens&&(d.Omens.Focusing||d.Omens.DoorBeatRunning))||(d.IsSmoke&&!d.IsTour&&!EchoInTests))return;
   ServiceProperty near=null;float nd=99;foreach(var p in d.Scene.Properties){if(!p||!p.Door)continue;float dd=Vector3.Distance(w,p.Door.position);if(dd<nd){nd=dd;near=p;}}
   if(!near||nd<8||nd>25||d.ResultAt(near.Index)==ServiceResult.Pending||near.Index==2||(near.Index==4&&d.NightIndex==1)||(near.Index==3&&d.NightIndex==0))return;
   var carAt=d.Scene.Car.position;if(Vector3.Distance(w,carAt)<14)return;var v=d.Scene.Walker.velocity;v.y=0;if(v.sqrMagnitude<.5f||Vector3.Dot(v.normalized,(carAt-w).normalized)<.5f)return;
   echoDone=true;echoStill=0;EchoRuns++;a.StartEcho(Random.Range(6,9));}
  readonly Vector3[] trail=new Vector3[16];int trailHead;float trailAt,nextHunt,stillFor,huntStepAt,ceilY;int huntSteps;bool huntedIn,listened,rattled;ServiceProperty hunted;
  public int HuntSteps {get;private set;} public static bool HuntInTests;public bool RoomAboveAt(Vector3 w)=>RoomAbove(w,out _);
  ServiceProperty HuntedHouse(Vector3 w){foreach(var e in d.Docket){if(e.Result!=ServiceResult.Pending)continue;var p=d.Property(e.Property);if(!p||!p.HasEncounter||d.IsFriendly(e.Property)||!d.EncounterTonight(e.Property))continue;if(ServiceLife.Indoors(p,w))return p;}return null;}
  bool RoomAbove(Vector3 w,out float y){y=0;int mask=~((1<<8)|(1<<9)|(1<<10));if(!Physics.Raycast(w+Vector3.up*.6f,Vector3.up,out var a,3.2f,mask,QueryTriggerInteraction.Ignore)||a.collider is TerrainCollider)return false;y=a.point.y;
   return Physics.Raycast(new Vector3(w.x,y+.3f,w.z),Vector3.up,out var b,3.5f,mask,QueryTriggerInteraction.Ignore);}
  // true while it owns the house noises (the random ones wait)
  bool Hunt(bool indoors,float pace){var w=d.Scene.Walker.transform.position;var h=indoors&&d.Player&&!d.Player.InCar&&!d.Horror.Active&&!(d.IsSmoke&&!d.IsTour&&!HuntInTests)?HuntedHouse(w):null;
   if(!h){huntedIn=false;huntSteps=0;hunted=null;return false;}
   if(!huntedIn||hunted!=h){huntedIn=true;hunted=h;for(int i=0;i<trail.Length;i++)trail[i]=w;rattled=false;nextHunt=Mathf.Max(nextHunt,Time.time+4f);}
   if(Time.time>trailAt){trailAt=Time.time+.15f;trailHead=(trailHead+1)%trail.Length;trail[trailHead]=w;}
   bool overhead=RoomAbove(w,out var cy);float speed=d.Player.HorizontalSpeed;
   if(speed<.2f)stillFor+=Time.deltaTime;else{stillFor=0;listened=false;}
   if(huntSteps>0){if(stillFor>.45f){huntSteps=0;listened=true;StartCoroutine(Listen(new Vector3(w.x,ceilY+.35f,w.z)));}
    else if(Time.time>huntStepAt){huntSteps--;huntStepAt=Time.time+Random.Range(.62f,.78f);var lag=trail[(trailHead+trail.Length-13)%trail.Length];d.Audio.Muffled("floorstep",new Vector3(lag.x,ceilY+.35f,lag.z),.34f,.8f,850f);HuntSteps++;}
    return true;}
   if(overhead&&!rattled&&stillFor>3f&&string.IsNullOrEmpty(d.Notice)){rattled=true;d.Audio.Muffled("rattle",new Vector3(w.x,cy+.35f,w.z),.16f,.9f,700f);}
   if(overhead&&speed>.5f&&Time.time>nextHunt&&string.IsNullOrEmpty(d.Notice)&&!d.Busy&&!d.Focusing&&!(d.Scenes&&d.Scenes.BuildingUp)){ceilY=cy;huntSteps=Random.Range(4,7);huntStepAt=Time.time+.3f;nextHunt=Time.time+Random.Range(14f,22f)/pace;return true;}
   return false;}
  System.Collections.IEnumerator Listen(Vector3 at){yield return new WaitForSeconds(1.3f);if(!d.Horror.Active)d.Audio.Muffled("woodstress",at,.12f,.75f,900f);}
  bool roofDone;int roofNight=-1;float parkedFor;public int RoofTaps {get;private set;} public int RoofTapsPlayed {get;private set;} public Vector3 LastRoofTap {get;private set;} public static bool RoofInTests;
  void Roof(bool car,bool threat){if(roofNight!=d.NightIndex){roofNight=d.NightIndex;roofDone=false;}
   var cp=d.Scene.Car.position;bool ok=!roofDone&&car&&!threat&&d.NightIndex>=1&&!d.Busy&&!d.PaperOpen&&string.IsNullOrEmpty(d.Notice)&&!(d.Blink&&d.Blink.Running)&&d.Player.Speed<=.3f&&!(d.IsSmoke&&!d.IsTour&&!RoofInTests)&&!(d.Scene.Depot&&ServiceInteraction.InDepot(cp,d.Scene.Depot.position));
   if(ok){ServiceProperty near=null;float nd=70f;foreach(var p in d.Scene.Properties){if(!p||!p.Door)continue;float dd=Vector3.Distance(cp,p.Door.position);if(p.Mailbox)dd=Mathf.Min(dd,Vector3.Distance(cp,p.Mailbox.position)+8f);if(dd<nd){nd=dd;near=p;}} /* V30: parked at the road end of a long drive counts */ok=near&&near.Index!=2&&d.ResultAt(near.Index)!=ServiceResult.Pending;}
   if(!ok){parkedFor=0;return;}parkedFor+=Time.deltaTime;if(parkedFor>=4f){roofDone=true;StartCoroutine(RoofRun());}}
  bool Threat()=>d.Horror.Active||d.Horror.Caught||d.Horror.Lingering||(d.Walter&&d.Walter.Chasing);
  System.Collections.IEnumerator RoofRun(){RoofTaps++;if(d.Audio)d.Audio.Quiet(4f,.8f);yield return new WaitForSeconds(1.1f);if(!d.Player.InCar||Threat())yield break;var car=d.Scene.Car;
   var at=d.NightIndex>=2?car.position-car.right*.95f+Vector3.up*1.25f:car.position+car.up*1.62f-car.forward*.35f;LastRoofTap=at;
   d.Audio.HorrorAt("taps",at,.42f,1.08f);yield return new WaitForSeconds(.32f);if(!d.Player.InCar||Threat())yield break;d.Audio.HorrorAt("taps",at,.38f,1.12f);if(d.Vehicle)d.Vehicle.Brownout(.25f);if(d.Story)d.Story.Unlock("taps");RoofTapsPlayed++;
   float t=0;while(t<8f){t+=Time.deltaTime;if(!d.Player.InCar){var w=d.Scene.Walker.transform.position;var f=d.Scene.View.transform.forward;f.y=0;d.Audio.HorrorAt("leaves",w-(f.sqrMagnitude>.001f?f.normalized:Vector3.forward)*15f,.12f);yield break;}yield return null;}}
  public void ResetForShift(){StopAllCoroutines();roofDone=false;roofNight=-1;parkedFor=0;echoDone=false;echoNight=-1;echoStill=0;huntSteps=0;huntedIn=false;hunted=null;if(d&&d.Audio)d.Audio.EchoLeft=0;} /* V30 */
  void Update(){
   if(!d||d.Phase!=ServicePhase.Playing||d.Audio.Hush||d.PaperOpen){if(bed)bed.volume=Mathf.MoveTowards(bed.volume,0,Time.unscaledDeltaTime*.2f);return;}
   bool car=d.Player.InCar;var w=d.Scene.Walker.transform.position;bool indoors=!car&&ServiceLife.UnderRoof(w)&&d.InsideVilla;bool threat=d.Horror.Active||d.Horror.Caught||(d.Walter&&d.Walter.Chasing);
   if(bed)bed.volume=Mathf.MoveTowards(bed.volume,(car||threat?.0f:indoors?.012f:.05f)*(1f-d.Audio.QuietK),Time.unscaledDeltaTime*.05f);
   if(d.Audio.QuietK>.3f){nextIn=Mathf.Max(nextIn,Time.time+2f);nextOut=Mathf.Max(nextOut,Time.time+2f);} /* V30: no random creak in the hush */
   // an owl up in the trees, off the road; from the car it is fainter (the glass)
   if(!threat&&!indoors&&Time.time>nextOwl){nextOwl=Time.time+Random.Range(26f,60f);var cv=d.Scene.View.transform;var od=Quaternion.Euler(0,Random.Range(0f,360f),0)*Vector3.forward;
    Owls++;d.Audio.Far("owl",cv.position+od*Random.Range(26f,46f)+Vector3.up*Random.Range(6f,11f),car?.3f:.62f,Random.Range(.95f,1.03f));}
   Echo(car,indoors,threat);Roof(car,threat||d.Horror.Lingering||d.Horror.ReturnArmed||(d.Omens&&d.Omens.BrakeShowing));
   if(car||threat)return;float pace=1+d.NightIndex*.45f;var cam=d.Scene.View.transform;
   if(!indoors&&Time.time>nextOut){nextOut=Time.time+Random.Range(7f,16f)/pace;
    // off to one side or behind, never in plain view ahead
    var dir=Quaternion.Euler(0,Random.Range(70f,290f),0)*cam.forward;dir.y=0;dir.Normalize();var at=cam.position+dir*Random.Range(9f,22f);
    if(Random.value<.7f){Rustles++;int n=Random.Range(2,5);for(int i=0;i<n;i++)StartCoroutine(Later(i*Random.Range(.28f,.5f),"leaves",at+Random.insideUnitSphere*.8f,Random.Range(.16f,.26f)));}
    else{Rustles++;d.Audio.HorrorAt("rustle",at,.14f);}}
   if(!indoors&&d.NightIndex>0&&Time.time>nextHorn){nextHorn=Time.time+Random.Range(110f,200f);var dir=Quaternion.Euler(0,Random.Range(0f,360f),0)*Vector3.forward;d.Audio.Far("horn",cam.position+dir*70f,.2f,1f);}
   if(Hunt(indoors,pace))return;
   if(indoors&&Time.time>nextIn){nextIn=Time.time+Random.Range(9f,20f)/pace;HouseNoises++;float pick=Random.value;
    var dir=Quaternion.Euler(0,Random.Range(0f,360f),0)*Vector3.forward;
    if(pick<.55f){// a few steps somewhere in the house - in the next room, or overhead
     bool above=Random.value<.4f;stepFrom=cam.position+dir*Random.Range(4f,8f)+(above?Vector3.up*1.6f:Vector3.down*1.3f);steps=Random.Range(2,5);stepAt=Time.time;}
    else if(pick<.8f)d.Audio.HorrorAt("woodstress",cam.position+dir*Random.Range(4f,9f),.13f,Random.Range(.75f,.95f));
    else d.Audio.HorrorAt("taps",cam.position+dir*Random.Range(3f,7f),.12f);}
   if(steps>0&&Time.time>stepAt){steps--;stepAt=Time.time+Random.Range(.55f,.8f);var side=Vector3.Cross(Vector3.up,(stepFrom-cam.position).normalized);stepFrom+=side*.55f;d.Audio.HorrorAt("floorstep",stepFrom,.16f,.85f);}
  }
  System.Collections.IEnumerator Later(float t,string pool,Vector3 at,float vol){yield return new WaitForSeconds(t);d.Audio.HorrorAt(pool,at,vol,Random.Range(.9f,1.08f));}
 }
}
