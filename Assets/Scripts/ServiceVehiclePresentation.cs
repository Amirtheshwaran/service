using UnityEngine;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
namespace ServiceGameV2 {
 public sealed class ServiceVehiclePresentation:MonoBehaviour {
  bool wasThreat;float tearUntil,resumeAt; /* V30 */
  ServiceDirector d;Camera mirror;RenderTexture image;Material mirrorMaterial;AudioSource radio;AudioClip[] stations;TextMesh display;
  Transform[] wipers;Quaternion[] wiperRest;AudioSource wiperAudio,roadAudio;float wiperTime;
  public float WiperAngle {get;private set;}
  public bool RadioOn {get;private set;} public int Station {get;private set;} public bool MirrorLive=>mirror&&mirror.enabled&&image.IsCreated();
  public bool StationsAvailable=>stations!=null&&stations.Length>=2&&stations.All(c=>c);
  public float RadioVolume=.65f; public RenderTexture MirrorTexture=>image;
  public string StationName=>stationNames[Station];
  readonly string[] stationNames={"88.5 · Night jazz","104.2 · Easy listening","91.7 · After hours"};
  // V27 ("hard to see when I'm coming up on a house... headlights would add a lot"): the low beams reach - they used to
  // fade out about 20 m ahead in the fog
  public static void BoostHeadlights(Transform car){if(!car)return;foreach(var l in car.GetComponentsInChildren<Light>(true))if(l.name=="Low beam"){l.intensity=85f;l.range=95f;l.spotAngle=64f;l.innerSpotAngle=30f;}}
  public void Initialize(ServiceDirector director){BoostHeadlights(director.Scene.Car);
   d=director;var glass=d.Scene.Cockpit.transform.Find("Rearview glass");MirrorGlass=glass;
   if(glass){image=new RenderTexture(1024,256,16){name="Rearview reflection"};image.Create();var o=new GameObject("Rearview camera");mirror=o.AddComponent<Camera>();mirror.transform.SetParent(d.Scene.Car,false);mirror.transform.localPosition=new Vector3(0,1.35f,-1.14f);mirror.transform.localRotation=Quaternion.Euler(0,180,0);mirror.fieldOfView=MirrorFov;mirror.nearClipPlane=.15f;mirror.farClipPlane=100;mirror.cullingMask=~((1<<8)|(1<<10));mirror.clearFlags=CameraClearFlags.SolidColor;mirror.targetTexture=image;mirror.depth=-10;mirror.GetUniversalAdditionalCameraData().renderShadows=false;
    // UV orientation belongs to the fitted glass, not to the camera feed.
    var scale=d.Scene.MirrorUVScale;
    mirrorMaterial=new Material(glass.GetComponent<Renderer>().sharedMaterial);mirrorMaterial.SetTexture("_BaseMap",image);mirrorMaterial.SetTextureScale("_BaseMap",scale);mirrorMaterial.SetTextureOffset("_BaseMap",new Vector2(scale.x<0?1:0,scale.y<0?1:0));glass.GetComponent<Renderer>().sharedMaterial=mirrorMaterial;SetMirrorGain(MirrorGain);}
   var audio=new GameObject("Dashboard radio");audio.transform.SetParent(d.Scene.Car,false);audio.transform.localPosition=new Vector3(.12f,.83f,.3f);radio=audio.AddComponent<AudioSource>();radio.playOnAwake=false;radio.loop=true;radio.spatialBlend=1;radio.minDistance=1.8f;radio.maxDistance=10;radio.rolloffMode=AudioRolloffMode.Linear;radio.dopplerLevel=0;audio.AddComponent<AudioLowPassFilter>().cutoffFrequency=3200;audio.AddComponent<AudioHighPassFilter>().cutoffFrequency=260;
   stations=new[]{Resources.Load<AudioClip>("Audio/Radio/George Street Shuffle"),Resources.Load<AudioClip>("Audio/Radio/Local Forecast - Elevator"),Resources.Load<AudioClip>("Audio/Radio/After Hours")};
   foreach(var text in d.Scene.Cockpit.GetComponentsInChildren<TextMesh>())if((text.text.Contains("88.5")||text.text.Contains("RADIO OFF"))){display=text;break;}
   wipers=d.Scene.Cockpit.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Rain wiper ")).ToArray();wiperRest=wipers.Select(t=>t.localRotation).ToArray();
   wiperAudio=Loop("Rain wiper motor","wiper",.10f);roadAudio=Loop("Tyres on wet road","road",0);
   {var bl=new GameObject("V30 brake lamps");bl.transform.SetParent(d.Scene.Car,false);bl.transform.localPosition=new Vector3(0,.85f,-1.95f);bl.transform.localRotation=Quaternion.Euler(14,180,0);
    brakeLamp=bl.AddComponent<Light>();brakeLamp.type=LightType.Spot;brakeLamp.color=new Color(1f,.07f,.04f);brakeLamp.range=16f;brakeLamp.spotAngle=120f;brakeLamp.innerSpotAngle=70f;brakeLamp.shadows=LightShadows.None;brakeLamp.cullingMask=~((1<<8)|(1<<10));brakeLamp.intensity=0;brakeLamp.enabled=false;}
   {var bo=new GameObject("Radio bleed");bo.transform.SetParent(audio.transform,false);bleedHiss=Bleed(bo);bleedVoice=Bleed(new GameObject("Radio bleed voice"),bo.transform);
    var lp=bo.AddComponent<AudioLowPassFilter>();lp.cutoffFrequency=2400f;var hp=bo.AddComponent<AudioHighPassFilter>();hp.cutoffFrequency=380f;}
   Refresh();
  }
  // V30 (road pass): the radio drifts near tonight's house - the song sags, hiss rises, something breathes under it; on night
  // three, after Vale's, it comes on by itself near home with June's tune under the static
  // V30 (road pass): brake lights - a red glow on the road behind, seen in the live mirror
  Light brakeLamp;public float BrakeLampPeak=420f,BrakeLampSag=1f;float lampSag=1f;public Light BrakeLamp=>brakeLamp;
  public const float MirrorFov=19f; /* V30: was 28 - at 9 m a figure was a tenth of the glass */
  public static float MirrorGain=4f; /* V30: the rear-view feed is rendered without the view's exposure; at night it showed next to nothing */
  public void SetMirrorGain(float g){if(mirrorMaterial){float k=Mathf.LinearToGammaSpace(Mathf.Max(0f,g));mirrorMaterial.SetColor("_BaseColor",new Color(k,k,k,1f));}}
  public Vector3 MirrorPoint{get{var r=MirrorGlass?MirrorGlass.GetComponent<Renderer>():null;return r?r.bounds.center:MirrorGlass?MirrorGlass.position:d.Scene.View.transform.position+d.Scene.View.transform.forward;}}
 public float BrakeLight=>brakeLamp?brakeLamp.intensity:0;public Camera MirrorCamera=>mirror;public Transform MirrorGlass {get;private set;}
  AudioSource bleedHiss,bleedVoice;float drift;string voicePool;bool autoOn;public float Drift=>drift;public int AutoOns {get;private set;} public static bool DriftInTests;
  AudioSource Bleed(GameObject o,Transform parent=null){if(parent)o.transform.SetParent(parent,false);var s=o.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=true;s.spatialBlend=1;s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=1.8f;s.maxDistance=10f;s.dopplerLevel=0;s.volume=0;
   if(parent){var lp=o.AddComponent<AudioLowPassFilter>();lp.cutoffFrequency=2400f;var hp=o.AddComponent<AudioHighPassFilter>();hp.cutoffFrequency=380f;}return s;}
  static void SetLoop(AudioSource s,float v){if(!s||!s.clip)return;s.volume=v;if(v>.001f&&!s.isPlaying)s.Play();else if(v<=.001f&&s.isPlaying)s.Stop();}
  float Near(int i,float far,float close){var p=d.Property(i);if(!p||!p.Mailbox)return 0f;var a=d.Scene.Car.position;var b=p.Mailbox.position;a.y=b.y=0;return Mathf.InverseLerp(far,close,Vector3.Distance(a,b));}
  float DriftTarget(bool playing,bool threat,out string pool){pool=null;if(threat||(d.Audio&&d.Audio.Hush)||!playing||d.NightIndex==0||(d.IsSmoke&&!d.IsTour&&!DriftInTests))return 0f;
   if(d.NightIndex==1){if(d.ResultAt(3)==ServiceResult.Pending){pool="breath";return Near(3,85f,30f);}return 0f;}
   if(d.ResultAt(1)==ServiceResult.Pending){pool="breath";return Near(1,85f,30f);}if(d.ResultAt(2)==ServiceResult.Pending){pool="lullaby";return Near(2,95f,35f);}return 0f;}
  bool autoTurnedOn;
  public void ResetForShift(){BrakeLampSag=lampSag=1f;if(autoTurnedOn){autoTurnedOn=false;RadioOn=false;Refresh();}autoOn=false;drift=0;voicePool=null;SetLoop(bleedHiss,0);SetLoop(bleedVoice,0);if(radio)radio.pitch=1f;}
  string StationText()=>RadioOn?(Station==0?"88.5 FM":Station==1?"104.2 FM":"91.7 FM"):"RADIO OFF";
  AudioSource Loop(string name,string clip,float volume){var o=new GameObject(name);o.transform.SetParent(d.Scene.Car,false);var source=o.AddComponent<AudioSource>();source.clip=Resources.LoadAll<AudioClip>("Audio/V12/"+clip).FirstOrDefault();source.loop=true;source.playOnAwake=false;source.volume=volume;source.spatialBlend=0;return source;}
  public bool RadioAudible=>d&&d.Phase==ServicePhase.Playing&&!d.PaperOpen&&RadioOn&&d.Player.InCar;
  public void ResetRadio(){autoTurnedOn=false;RadioOn=false;Refresh();}
  public void ToggleRadio(){d.Audio.HorrorAt("switch",d.Scene.View.transform.position,.12f);RadioOn=!RadioOn;autoTurnedOn=false;Refresh();}
  public void NextStation(){Station=(Station+1)%stations.Length;RadioOn=true;autoTurnedOn=false;Refresh();}
  void Refresh(){if(display)display.text=RadioOn?(Station==0?"88.5 FM":Station==1?"104.2 FM":"91.7 FM"):"RADIO OFF";if(RadioOn&&stations[Station]){radio.clip=stations[Station];radio.Play();}else radio.Stop();}
  // V30 (road pass): a brownout - the beams stutter, the dash glow sinks, the wipers hang, the radio crackles
  Light[] beams;float brownAt=-99,brownLen;public int Brownouts {get;private set;} public float BeamScale {get;private set;}=1f;
  static readonly float[] Stutter={1f,.35f,.95f,.1f,.8f,.3f,1f,.55f,1f};
  public void Brownout(float len=.63f){brownAt=Time.time;brownLen=len;Brownouts++;}
  void Update(){if(!d)return;bool playing=d.Phase==ServicePhase.Playing&&!d.PaperOpen;
   {float bt=Time.time-brownAt;float bk=1f;if(bt>=0&&bt<brownLen){bool calm=d.Storm&&!d.Storm.FlashesEnabled;bk=calm?1f-.45f*Mathf.Sin(Mathf.PI*bt/brownLen):Stutter[Mathf.Clamp((int)(bt/.07f),0,Stutter.Length-1)];}
    if(beams==null&&d.Scene.Car)beams=System.Array.FindAll(d.Scene.Car.GetComponentsInChildren<Light>(true),l=>l.name=="Low beam");
    if(beams!=null&&(bk<1f||BeamScale<1f))foreach(var bl in beams)if(bl)bl.intensity=85f*bk;BeamScale=bk;ServiceDrivingHands.Dim=bk;}
   if(brakeLamp){lampSag=Mathf.MoveTowards(lampSag,BrakeLampSag,Time.deltaTime*6f);float bi=Mathf.MoveTowards(brakeLamp.intensity,playing&&d.Player.InCar&&d.Player.Braking?BrakeLampPeak*BeamScale*lampSag:0,Time.deltaTime*BrakeLampPeak*10f);brakeLamp.intensity=bi;brakeLamp.enabled=bi>.01f;}
   bool wiping=wipers.Length>0&&playing&&d.Player.InCar&&d.Player.EngineRunning&&d.Storm.IsRaining;
   if(wiping&&BeamScale>.5f)wiperTime+=Time.deltaTime;
   WiperAngle=wiping?Mathf.Sin(wiperTime*3.7f-Mathf.PI*.5f)*41+41:Mathf.MoveTowards(WiperAngle,0,Time.deltaTime*120);
   for(int i=0;i<wipers.Length;i++)wipers[i].localRotation=wiperRest[i]*Quaternion.Euler(0,0,WiperAngle);
   if(wiping&&!wiperAudio.isPlaying)wiperAudio.Play();else if(!wiping)wiperAudio.Stop();
   bool rolling=playing&&d.Player.InCar&&d.Player.Speed>.3f;
   if(rolling&&!roadAudio.isPlaying)roadAudio.Play();else if(!rolling)roadAudio.Stop();roadAudio.volume=Mathf.Clamp01(d.Player.Speed/14)*.12f;
   if(mirror){mirror.enabled=playing&&d.Player.InCar;mirror.backgroundColor=RenderSettings.fogColor;}
   bool threat=d.Horror.Active||d.Horror.Caught||d.Horror.Lingering||(d.Scare&&d.Scare.Playing)||(d.Walter&&d.Walter.Chasing); /* V30 */
   if(threat&&!wasThreat&&RadioOn&&playing&&d.Audio){var st=d.Audio.Pool("static");if(st){resumeAt=radio.clip==stations[Station]?radio.time:0f;radio.clip=st;radio.time=Random.Range(0f,Mathf.Max(0f,st.length-1f));radio.volume=.24f*RadioVolume;radio.Play();tearUntil=Time.time+.7f;}}
   if(!threat&&wasThreat&&RadioOn){Refresh();if(radio.clip==stations[Station]&&radio.clip)radio.time=Mathf.Min(resumeAt,radio.clip.length-.5f);}wasThreat=threat;
   {float tgt=DriftTarget(playing,threat,out var pool);drift=Mathf.MoveTowards(drift,tgt,Time.deltaTime*(tgt>drift?.35f:1.2f));
    if(bleedHiss&&!bleedHiss.clip&&d.Audio)bleedHiss.clip=d.Audio.Pool("static");
    if(pool!=null&&pool!=voicePool&&d.Audio&&bleedVoice){var vc=d.Audio.Pool(pool);if(vc){bleedVoice.clip=vc;bleedVoice.time=Random.Range(0f,Mathf.Max(0f,vc.length-1f));voicePool=pool;if(bleedVoice.isPlaying)bleedVoice.Play();}}
    float onK=RadioOn?1f:.45f,carK=d.Player.InCar?1f:.5f;SetLoop(bleedHiss,threat?0:drift*.2f*RadioVolume*onK*carK);SetLoop(bleedVoice,threat?0:Mathf.SmoothStep(0,1,(drift-.45f)/.4f)*.15f*RadioVolume*onK*carK);
    radio.pitch=drift>.001f?1f-.05f*drift+(Mathf.PerlinNoise(Time.time*.7f,.3f)-.5f)*.03f*drift:1f;
    if(display&&RadioOn)display.text=drift>.4f&&Mathf.PerlinNoise(Time.time*6f,.1f)>.62f?"--.- FM":StationText();
    if(!autoOn&&d.NightIndex==2&&d.ResultAt(1)!=ServiceResult.Pending&&d.ResultAt(2)==ServiceResult.Pending&&d.Player.InCar&&playing&&!threat&&!(d.Blink&&d.Blink.Running)&&Near(2,95f,35f)>0f&&!(d.IsSmoke&&!d.IsTour&&!DriftInTests)){
     autoOn=true;AutoOns++;if(!RadioOn){if(d.Audio)d.Audio.HorrorAt("switch",radio.transform.position,.14f);RadioOn=true;autoTurnedOn=true;Refresh();}}}
   if(Time.time>=tearUntil)radio.volume=Mathf.MoveTowards(radio.volume,playing&&RadioOn&&!threat?(d.Player.InCar?.22f:.1f)*RadioVolume*(1f-.65f*drift):0,Time.unscaledDeltaTime*(threat?4f:1f));
   if(!playing||!d.Player.InCar||d.InputBlocked)return;var k=Keyboard.current;if(k!=null){if(k[Key.V].wasPressedThisFrame)ToggleRadio();if(k[Key.B].wasPressedThisFrame)NextStation();}
  }
  void OnDestroy(){if(image){image.Release();Destroy(image);}if(mirrorMaterial)Destroy(mirrorMaterial);}
 }
}
