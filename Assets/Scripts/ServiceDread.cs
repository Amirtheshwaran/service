using UnityEngine;
namespace ServiceGameV2 {
 // V21: the feeling that something is right behind you, in the manner of Fears to Fathom's pursuits - not louder
 // roars, but the picture and the sound coming apart as it closes.
 //  - Threat (0..1) follows the pursuer's distance; while it is behind you it reads higher than in front.
 //  - Picture: camcorder tape damage (ServiceCamcorder.Glitch) - torn bands, a rolling tracking line, slipping colour.
 //  - Sound: the pursuit score (Kevin MacLeod "Anxiety", CC-BY) under a recorded eerie drone (NOX, CC0) that rises
 //    and distorts as it closes; your own panicked breathing (NOX, CC0); its breath placed just behind your head when
 //    it is at your back; and short bursts of tape static with the worst tears.
 //  - The stand-still watcher gets a slow dark bed instead (Kevin MacLeod "Penumbra", CC-BY).
 public sealed class ServiceDread:MonoBehaviour {
  int lastPresses;float steadyUntil;public float PanicLevel {get;private set;} /* V30 */
  ServiceDirector d;AudioSource drone,panic,watch,tape;AudioDistortionFilter grit;AudioClip[] panicClips,shockClips,breathClips;
  float threat,spike,nextBehind,staticFor;PursuitPhase lastPhase;bool windedSaid;
  public static bool StutterInTests;public static float StutterNear=6f;public int TorchStutters {get;private set;} float nextStutter,burstT,dipLevel;int burstLeft;bool dipOn; /* V30 */
  public float HandShake {get;private set;} /* V30: 0..1, the hand holding the torch shakes (ServiceHands) */
  public float Threat=>threat;public float GlitchLevel {get;private set;}public int BehindCues {get;private set;}public int Stings {get;private set;}
  public void Initialize(ServiceDirector director){
   d=director;var cam=d.Scene.View.transform;
   drone=Loop("Dread drone",cam,Resources.Load<AudioClip>("Audio/V21/drone/drone_0"));grit=drone.gameObject.AddComponent<AudioDistortionFilter>();grit.distortionLevel=0;
   panic=Loop("Panicked breathing",cam,null);watch=Loop("Watcher score",cam,Resources.Load<AudioClip>("Audio/V21/dread/Penumbra"));
   tape=Loop("Tape static",cam,Resources.Load<AudioClip>("Audio/V5/static/static_0"));
   panicClips=Resources.LoadAll<AudioClip>("Audio/V21/panic");shockClips=Resources.LoadAll<AudioClip>("Audio/V21/shock");breathClips=Resources.LoadAll<AudioClip>("Audio/V5/breath");
  }
  AudioSource Loop(string name,Transform parent,AudioClip clip){var g=new GameObject(name);g.transform.SetParent(parent,false);var s=g.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=true;s.spatialBlend=0;s.volume=0;s.clip=clip;s.dopplerLevel=0;return s;}
  static void Fade(AudioSource s,float target,float rate){if(!s||!s.clip)return;s.volume=Mathf.MoveTowards(s.volume,target,rate*Time.unscaledDeltaTime);if(s.volume>0.001f&&!s.isPlaying){s.time=Random.Range(0,s.clip.length*.5f);s.Play();}else if(s.volume<=0.001f&&s.isPlaying)s.Stop();}
  void Update(){
   if(!d||d.Horror==null)return;var h=d.Horror;bool playing=d.Phase==ServicePhase.Playing;
   if(!playing){ServiceCamcorder.Glitch=d.Phase==ServicePhase.Paused?0:ServiceCamcorder.Glitch*.9f;Fade(drone,0,2);Fade(panic,0,2);Fade(watch,0,1);Fade(tape,0,4);ServiceTorchExposure.Stutter=1f;burstLeft=0;dipOn=false;HandShake=0;return;}
   var view=d.Scene.View.transform;float want=0;bool behind=false;float dist=99;
   if(h.Phase!=lastPhase){
    if(h.Phase==PursuitPhase.Reveal){spike=1;Sting(.55f);Jolt=Mathf.Max(Jolt,.6f);}
    if(h.Phase==PursuitPhase.Attack){spike=1.4f;}
    lastPhase=h.Phase;
   }
   if((h.Active||h.Caught)&&h.Agent){
    var to=h.Agent.transform.position-view.position;dist=to.magnitude;to.y=0;var f=view.forward;f.y=0;
    behind=Vector3.Dot(f.normalized,to.normalized)<-.15f;
    float near=1-Mathf.Clamp01((dist-1.5f)/(d.Player.InCar?12f:17f));
    want=Mathf.Max(.3f,near*(behind?1:.82f));
    if(h.Caught)want=1;
    if(h.NerveActive)want=Mathf.Lerp(.3f,.92f,h.Fear); /* V30 (Outlast): the picture wears with your nerve */
    if(h.Active&&h.PropertyIndex>=0&&d.Property(h.PropertyIndex).Encounter==EncounterKind.LookAway)spike=Mathf.Max(spike,Mathf.Clamp01(h.GazeSeconds/1.1f)*.7f); /* looking at it tears the tape */
   }
   if(h.NervePresses!=lastPresses){lastPresses=h.NervePresses;steadyUntil=Time.time+.5f;}
   threat=Mathf.MoveTowards(threat,want,Time.deltaTime*(want>threat?1.6f:.5f));spike=Mathf.Max(0,spike-Time.deltaTime*1.8f);
   // picture
   float glitch=Mathf.Clamp01(threat*threat*.62f+spike*.55f);
   // V28 ("subtle camera effects... natural and unsettling rather than an obvious effect"): now and then, with nothing
   // near, the tape wears for a moment - a tracking line rolls through and the colours slip (no tearing at this level);
   // more often on later nights, and whenever she is standing there
   if(!h.Active&&!h.Caught&&(!d.IsSmoke||d.IsTour)&&d.Phase==ServicePhase.Playing){if(nextWear<=0)nextWear=Time.time+Random.Range(40f,80f);if(Time.time>nextWear){wearUntil=Time.time+Random.Range(.15f,.35f);nextWear=Time.time+(d.NightIndex>=1?Random.Range(30f,75f):Random.Range(50f,110f));}
    if(d.Blink&&d.Blink.FigureShown)wearUntil=Mathf.Max(wearUntil,Time.time+.1f);if(Time.time<wearUntil)glitch=Mathf.Max(glitch,.12f);}
   if(d.Storm&&!d.Storm.FlashesEnabled)glitch*=.5f;
   GlitchLevel=glitch;ServiceCamcorder.Glitch=glitch;
   // sound
   bool chase=h.Phase==PursuitPhase.Chase&&h.Agent&&d.Property(Mathf.Max(0,h.PropertyIndex)).Encounter==EncounterKind.Pursuit;
   bool watcher=h.Active&&h.PropertyIndex>=0&&d.Property(h.PropertyIndex).Encounter==EncounterKind.LookAway;
   Jolt=Mathf.MoveTowards(Jolt,0,Time.deltaTime*3.5f);Tremor=chase&&!d.Player.InCar?Mathf.Clamp01((threat-.72f)/.28f):0;
   Fade(drone,h.Caught?0:h.Active?Mathf.Lerp(.08f,.42f,threat)*d.Audio.MusicVolume:0,h.Caught?10f:.5f); /* V30: the drone stops dead at the catch */
   if(drone.isPlaying){drone.pitch=Mathf.Lerp(1f,.86f,threat);grit.distortionLevel=Mathf.Clamp01((threat-.55f)*1.6f)*.55f;}
   Fade(watch,watcher?.32f*d.Audio.MusicVolume:0,watcher?.25f:.4f);
   // your own breathing: fast and ragged while it is after you, settling after
   // V22: out of breath (stamina), even with nothing behind you; louder and rougher when winded
   var pl=d.Player;bool blown=!pl.InCar&&!watcher&&(pl.Winded||pl.Stamina<.6f);float exert=Mathf.Max(Mathf.Clamp01(pl.HorizontalSpeed/5f),1-pl.Stamina);
   bool holding=watcher&&h.NerveActive;
   if((chase||blown||holding)&&panicClips.Length>0&&(!panic.isPlaying||panic.clip==null)){panic.clip=panicClips[Random.Range(0,panicClips.Length)];}
   Fade(panic,holding?Mathf.Lerp(.04f,.34f,h.Fear)*(Time.time<steadyUntil?.35f:1f):chase&&!pl.InCar?Mathf.Lerp(.16f,.40f,exert):h.Active?.08f:blown?Mathf.Lerp(0,.14f,1-pl.Stamina):0,chase?.6f:.25f);
   if(panic.isPlaying)panic.pitch=holding?Mathf.Lerp(.88f,1.12f,h.Fear):pl.Winded?.93f:1f;
   PanicLevel=panic.volume;
   // V30 (Alien: Isolation, Outlast): lights falter near it - the car's lamps already brown out around it; the hand torch
   // stutters when it is a few steps behind you in a chase, and when your nerve is going with the watcher at your back.
   // The nearer it is the more often; FLASHES off keeps the torch steady.
   {float rate=0;bool may=(!d.IsSmoke||d.IsTour||StutterInTests)&&d.Storm&&d.Storm.FlashesEnabled&&!pl.InCar;
    if(may&&chase&&dist<StutterNear)rate=Mathf.Lerp(.6f,1.8f,1-Mathf.Clamp01((dist-1.5f)/(StutterNear-1.5f)));else if(may&&holding&&h.Fear>.55f)rate=Mathf.Lerp(.3f,1.2f,(h.Fear-.55f)/.45f);
    if(rate>0&&burstLeft<=0&&Time.time>nextStutter&&Random.value<Time.deltaTime*rate){burstLeft=Random.Range(2,4);burstT=0;dipOn=false;nextStutter=Time.time+.8f;TorchStutters++;}
    if(burstLeft>0){burstT-=Time.deltaTime;if(burstT<=0){dipOn=!dipOn;if(dipOn){dipLevel=Random.Range(.1f,.35f);burstT=Random.Range(.05f,.1f);}else{burstLeft--;burstT=Random.Range(.04f,.09f);}}}else dipOn=false;
    ServiceTorchExposure.Stutter=dipOn?dipLevel:1f;}
   // V30 (Outlast, RE7): your hand shakes - with the watcher at your back as your nerve goes, and held frozen on Bell's stairs
   {float shakeTo=holding?Mathf.Clamp01((h.Fear-.15f)/.7f):d.Scenes&&d.Scenes.Frozen?.7f:0f;HandShake=Mathf.MoveTowards(HandShake,shakeTo,Time.deltaTime*(shakeTo>HandShake?1.5f:.8f));}
   if(chase&&pl.Winded&&!windedSaid&&string.IsNullOrEmpty(d.Notice)){windedSaid=true;d.Say(ServiceScript.ChaseWinded);}
   if(!h.Active)windedSaid=false;
   // tape static rides the worst tears
   staticFor-=Time.deltaTime;if(glitch>.45f&&Random.value<Time.deltaTime*glitch*3)staticFor=Random.Range(.08f,.22f);
   Fade(tape,staticFor>0?.14f*glitch:0,6);
   // something at your back: its breath, just behind your head
   if(chase&&behind&&dist<9&&Time.time>nextBehind&&breathClips.Length>0&&!d.Player.InCar){
    nextBehind=Time.time+Random.Range(2.6f,4.8f);var at=view.position-view.forward*1.1f+Vector3.up*.05f;
    var g=new GameObject("Breath at your back");g.transform.position=at;var s=g.AddComponent<AudioSource>();s.clip=breathClips[Random.Range(0,breathClips.Length)];s.spatialBlend=1;s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=.5f;s.maxDistance=6;s.volume=Mathf.Lerp(.16f,.3f,1-dist/9f);s.dopplerLevel=0;s.Play();Destroy(g,Mathf.Min(s.clip.length,4)+.1f);
    BehindCues++;spike=Mathf.Max(spike,.35f);}
  }
  void Sting(float volume){if(shockClips==null||shockClips.Length==0)return;var clip=shockClips[Random.Range(0,shockClips.Length)];var src=d.Scene.View.GetComponent<AudioSource>();if(!src){src=d.Scene.View.gameObject.AddComponent<AudioSource>();src.spatialBlend=0;src.playOnAwake=false;}src.PlayOneShot(clip,volume);Stings++;}
  // V22: a short spike of tape damage for a scripted scare outside a pursuit (the Vale glimpse)
  public void Pulse(float amount){spike=Mathf.Max(spike,amount);Jolt=Mathf.Max(Jolt,amount);}
  public float Jolt {get;private set;} public float Tremor {get;private set;} /* V30: the view flinches; it trembles when it is close behind */
  float nextWear,wearUntil;
  public void ResetForShift(){threat=spike=0;nextWear=wearUntil=0;ServiceCamcorder.Glitch=0;ServiceTorchExposure.Stutter=1f;burstLeft=0;dipOn=false;nextStutter=0;HandShake=0;foreach(var s in new[]{drone,panic,watch,tape})if(s){s.Stop();s.volume=0;}}
 }
}
