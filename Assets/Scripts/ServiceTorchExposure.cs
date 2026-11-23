using UnityEngine;
namespace ServiceGameV2 {
 // V23: the hand torch is an inverse-square spot, so a note or a door at arm's length took ~40x the light it gets at
 // five metres and burned to plain white (the playtest: "while the note is on the door, if I use the flashlight nothing
 // is visible"). Like the auto-iris on a real camcorder, the torch eases down as the surface it points at comes closer.
 public sealed class ServiceTorchExposure:MonoBehaviour {
  float runK,roofAt,thicketAt;bool outdoors,inThicket;public bool InThicket=>inThicket; /* V30: the camera inside a bush */public static float RunBoost=2.8f; /* V30: running out of doors (2.2 left a winded flight down a drive near-black) */
  public static float Flicker=1f; /* V30: a scene's torch stutter (Bell's freeze) that the exposure pass keeps */
  public static float Stutter=1f; /* V30: the torch falters when it is right behind you (ServiceDread) */
  ServiceDirector d;Light torch;float baseIntensity,scale=1,nextScan;readonly System.Collections.Generic.List<SkinnedMeshRenderer> figures=new System.Collections.Generic.List<SkinnedMeshRenderer>();
  public float Scale=>scale;public float LastDistance {get;private set;} public int Figures=>figures.Count;public int Updates {get;private set;} public static bool Trace;public string Why {get;private set;}="";
  // V27 ("the flashlight does not flash unless you're against a surface"): a real torch throw - six times the light,
  // further and a little wider; the auto-iris (Near) now holds everything inside four metres at one exposure, so a
  // door at arm's length is no brighter than the hall four metres off, and past that it carries down the hall.
  public const float Near=4f,Floor=.03f,Throw=26f;
  public void Initialize(ServiceDirector director){d=director;torch=d.Scene.Flashlight;
   if(torch){torch.intensity=Throw;torch.range=42f;torch.spotAngle=56f;torch.innerSpotAngle=24f;baseIntensity=torch.intensity;}}
  void LateUpdate(){
   if(!torch||!torch.enabled){runK=0;return;}Updates++; /* V30 (review): the run boost does not wait, frozen, for the next time the torch is lit */
   float dist=Near+.5f;var from=torch.transform.position;var ray=new Ray(from,torch.transform.forward);bool running=d.Player&&!d.Player.InCar&&(d.Player.Running&&d.Player.HorizontalSpeed>3f||d.Player.HorizontalSpeed>1.4f&&(d.Player.Winded||d.Horror&&d.Horror.Active&&d.Horror.Phase==PursuitPhase.Chase)); /* V30 */
   // V27 redo: the bright middle of the beam, not one thread down its centre (one ray went past Walter's ear into the
   // empty house behind him and the iris stayed wide open on his face): the centre and four rays 9 degrees out
   var fwd=torch.transform.forward;var up=torch.transform.up;var right=torch.transform.right;
   for(int k=0;k<5;k++){var dir=k==0?fwd:Quaternion.AngleAxis(9f,k==1?up:k==2?-up:k==3?right:-right)*fwd;
    foreach(var h in Physics.SphereCastAll(new Ray(from,dir),.05f,Near+.5f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore)){if(h.collider is CharacterController)continue;if(running&&h.normal.y>.7f)continue;if(d.Scene.Walker&&h.collider.transform.IsChildOf(d.Scene.Walker.transform))continue;if(h.distance>0&&h.distance<dist)dist=h.distance;}}
   // people and creatures. They have no ordinary colliders, so the beam went straight through them to whatever was behind;
   // anyone drawn (a skinned figure: residents, Rex, the presence, the woman) inside the bright cone counts as the surface
   if(Time.time>nextScan){nextScan=Time.time+.4f;figures.Clear();var eye=d.Scene.View.transform;
    foreach(var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)){if(!r.enabled||!r.gameObject.activeInHierarchy||r.transform.IsChildOf(eye)||(d.Scene.Walker&&r.transform.IsChildOf(d.Scene.Walker.transform)))continue;if((r.bounds.center-eye.position).sqrMagnitude<(Near+3f)*(Near+3f))figures.Add(r);}}
   foreach(var r in figures){if(!r||!r.enabled||!r.gameObject.activeInHierarchy)continue;var b=r.bounds;var to=b.center-from;float fd=to.magnitude;if(fd>Near+.5f||fd<.01f)continue;
    if(Vector3.Angle(fwd,to)<15f||b.IntersectRay(ray)){fd=Mathf.Max(.3f,Vector3.Distance(b.ClosestPoint(from),from));if(fd<dist)dist=fd;}}
   if(Time.time>=thicketAt){thicketAt=Time.time+.1f;inThicket=false;var cp=d.Scene.View.transform.position;foreach(var z in ServiceBrushZone.Active){if(!z||!z.name.StartsWith("TreeCreator_Bush"))continue;var dz=cp-z.Center;if(dz.y>-.5f&&dz.y<2.4f&&new Vector2(dz.x,dz.z).sqrMagnitude<z.Radius*z.Radius*.36f){inThicket=true;break;}}}
   if(inThicket)dist=Mathf.Min(dist,.6f); /* V30: leaves at the lens */
   // the note sits on the door: aim at it within reach and it counts as the surface (its quads have no collider)
   if(Trace){var sb=new System.Text.StringBuilder();sb.Append($"from {from:F2} dir {ray.direction:F2}; hits:");foreach(var h in Physics.SphereCastAll(ray,.05f,Near+.5f,~0,QueryTriggerInteraction.Collide))sb.Append($" {h.collider.name}(L{h.collider.gameObject.layer},{h.distance:F2},{h.collider.GetType().Name})");sb.Append("; near figures:");foreach(var r in figures){if((r.bounds.center-from).sqrMagnitude<9f){var b=r.bounds;b.Expand(-.08f);sb.Append($" {r.name} {b.center:F2}/{b.size:F2} hit {b.IntersectRay(ray,out float q)} {q:F2};");}}Why=sb.ToString();}
   LastDistance=dist;float want=Mathf.Clamp((dist*dist)/(Near*Near),Floor,1f);
   scale=Mathf.MoveTowards(scale,want,Time.deltaTime*(want<scale?6f:2.5f));
   if(Time.time>=roofAt){roofAt=Time.time+.25f;outdoors=d.Scene.Walker&&!ServiceLife.UnderRoof(d.Scene.Walker.transform.position);}
   runK=Mathf.MoveTowards(runK,running&&outdoors?1f:0f,Time.deltaTime*(running&&outdoors?3f:1.5f));
   torch.intensity=baseIntensity*scale*Flicker*Stutter*(1f+(RunBoost-1f)*runK);}
 }
}
