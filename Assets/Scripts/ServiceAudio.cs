using System.Collections.Generic;
using UnityEngine;

namespace ServiceGameV2
{
    public sealed class ServiceAudio : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        ServiceDirector d;
        AudioSource engine, dog, ambience, cabin, wind, tension, room,rain,music;
        AudioLowPassFilter rainFilter;
        Vector3 lastBrushPosition;float brushCheck,brushCooldown;
        public int BrushEvents {get;private set;}
        public string LastFootstepPool {get;private set;}="grass";
        public int MonsterSteps {get;private set;}
        public string LastMonsterFootstepPool {get;private set;}
        public readonly HashSet<string> MonsterStepSurfaces=new HashSet<string>();
        public float MusicVolume=.7f;
        public float ChaseLevel=>tension?tension.volume:0;
        // V30 (RE7/Outlast/Alien: Isolation - the world goes quiet before it happens)
        float quietUntil,quietDepth,quietK,holdK,nextHold;public float QuietK=>quietK;
        public void Quiet(float seconds,float depth=.85f){if(Time.time>quietUntil)quietDepth=0;quietUntil=Mathf.Max(quietUntil,Time.time+seconds);quietDepth=Mathf.Max(quietDepth,depth);}
        public void CutScore(){pursuing=false;if(tension){tension.volume=0;tension.Stop();}}
        readonly Dictionary<string,AudioClip[]> pools=new Dictionary<string,AudioClip[]>();
        readonly Dictionary<string,int> previous=new Dictionary<string,int>();
        float nextAtmosphere=12;
        public string LastSurface {get;private set;}="grass";
        bool pursuing;
        static bool silentTest;
        readonly List<AudioSource> forestPockets=new List<AudioSource>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void TestSilence(){silentTest=System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-serviceSmoke"||a=="-silent")||System.Environment.GetEnvironmentVariable("SERVICE_SILENT_TEST")=="1";if(TourAudio)silentTest=false;if(silentTest)AudioListener.volume=0;}
        // V21: the review tour can record the game's sound with the picture (-tourAudio); then the game is not silenced.
        public static bool TourAudio=>System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-tourAudio");
        public float Volume = .8f;
        public void Initialize(ServiceDirector director)
        {
            d = director;
            silentTest|=d.IsSmoke&&!TourAudio;AudioListener.volume=silentTest?0:Volume;
            AudioListener.pause=false;if(!d.IsSmoke)Volume=Mathf.Clamp01(PlayerPrefs.GetFloat("SERVICE.volume",.8f));
            if(!d.IsSmoke)MusicVolume=Mathf.Clamp01(PlayerPrefs.GetFloat("SERVICE.music",.7f));
            tension=Source("Horror pursuit score",d.Scene.View.transform,0);var chase23=Resources.LoadAll<AudioClip>("Audio/V23/chase");tension.clip=chase23.Length>0?chase23[0]:Resources.Load<AudioClip>("Audio/V21/chase/Anxiety")??Pick("chase");tension.loop=true;tension.volume=0;
            music=Source("Traversal score",d.Scene.View.transform,0);music.clip=Pick("traversal");music.loop=true;music.volume=0;if(music.clip)music.Play();
            rain=Source("Recorded rainfall",d.Scene.View.transform,0);rain.clip=Pick("rain");rain.loop=true;rain.volume=0;rainFilter=rain.gameObject.AddComponent<AudioLowPassFilter>();if(rain.clip)rain.Play();
            engine = Source("Recorded engine", d.Scene.Car, 0);
            dog = Source("Recorded distant dog", transform, 1);
            ambience = Source("Recorded rural ambience", d.Scene.View.transform, 0);
            cabin = Source("Recorded cabin sounds", d.Scene.View.transform, 0);
            wind = Source("Recorded wind through trees", d.Scene.View.transform, 0);
            wind.clip = Pick("forestwind"); wind.loop = true; wind.volume = .09f;
            if (wind.clip != null) wind.Play();
            engine.clip = Clip("engine"); engine.loop = true; engine.volume = .17f;
            ambience.clip = Resources.Load<AudioClip>("Audio/V17/crickets") ?? Pick("night"); ambience.loop = true; ambience.volume = .065f;
            // V17: recorded distant dogs (felix.blume, CC0) under the crickets.
            distantDogs = Source("Recorded distant dogs", d.Scene.View.transform, 0); distantDogs.clip = Resources.Load<AudioClip>("Audio/V17/distant_dogs"); distantDogs.loop = true; distantDogs.volume = .035f; if (distantDogs.clip != null) distantDogs.Play();
            if (ambience.clip != null) ambience.Play();
            room=Source("House room tone",d.Scene.View.transform,0);room.clip=Pick("roomtone");room.loop=true;room.volume=0;if(room.clip)room.Play();
            for(int i=1;i<d.Scene.Route.Length;i+=Mathf.Max(1,d.Scene.Route.Length/5)){
                var pocket=Source("Recorded woodland insects",transform,1);pocket.transform.position=d.Scene.Route[i].position+new Vector3(i%2==0?19:-19,2,0);pocket.clip=Pick("insects");pocket.loop=true;pocket.volume=0;pocket.minDistance=4;pocket.maxDistance=32;
                if(pocket.clip){pocket.time=Random.Range(0,pocket.clip.length);pocket.Play();}forestPockets.Add(pocket);
            }
        }
        AudioSource Source(string name, Transform parent, float spatial)
        {
            GameObject o = new GameObject(name);
            o.transform.SetParent(parent, false);
            AudioSource source = o.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = spatial;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3; source.maxDistance = 42;
            source.dopplerLevel = 0;
            return source;
        }
        AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + name);
                clips[name] = clip;
                if (clip == null) Debug.LogWarning("Recorded audio unavailable; leaving silence: Resources/Audio/" + name);
            }
            return clip;
        }
        AudioClip Pick(string name){
            if(!pools.TryGetValue(name,out var pool)){float lt0=Time.realtimeSinceStartup;pool=Resources.LoadAll<AudioClip>("Audio/V35/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V29/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V27/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V23/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V21/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V15/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V13/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V12/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V9/"+name);if(pool.Length==0)pool=Resources.LoadAll<AudioClip>("Audio/V5/"+name);pools[name]=pool;Loads++;LastLoad=name+" "+((Time.realtimeSinceStartup-lt0)*1000f).ToString("F0")+" ms at "+Time.realtimeSinceStartup.ToString("F0")+" s";}
            if(pool.Length==0)return Clip(name);
            int last=previous.TryGetValue(name,out var n)?n:-1;int index=Random.Range(0,pool.Length);if(pool.Length>1&&index==last)index=(index+1)%pool.Length;previous[name]=index;return pool[index];
        }
        AudioSource distantDogs; /* V30: kept, so the hush and the indoor mix reach it */
        void Update()
        {
            AudioListener.volume = silentTest ? 0 : Volume;
            if (ignition && ignition.isPlaying && d.Phase != ServicePhase.Playing && d.Phase != ServicePhase.Paused) ignition.Stop(); /* V30 */
            SyncVehicleAudio();
            AudioListener.pause=d.Phase==ServicePhase.Paused;
            if(AudioListener.pause)return;
            if(Time.time>nextHold){nextHold=Time.time+.15f;holdK=0;if(d.Phase==ServicePhase.Playing&&d.Player&&!d.Player.InCar&&!d.Horror.Active&&!d.Horror.Caught){var w=d.Scene.Walker.transform.position;
              foreach(var e in d.Docket){if(e.Result!=ServiceResult.Pending)continue;var hp=d.Property(e.Property);if(!hp||!hp.HasEncounter||!hp.DeliveryPoint||d.IsFriendly(e.Property)||!d.EncounterTonight(e.Property))continue;
                if(!ServiceLife.Indoors(hp,w)||Mathf.Abs(w.y-hp.DeliveryPoint.position.y)>1.6f)continue;holdK=Mathf.Max(holdK,Mathf.InverseLerp(5.5f,2f,Vector3.Distance(w,hp.DeliveryPoint.position)));}}}
            {float want=Mathf.Max(holdK*.8f,Time.time<quietUntil?quietDepth:0);quietK=Mathf.MoveTowards(quietK,want,Time.unscaledDeltaTime*(want>quietK?1.2f:2.5f));}
            float qm=1f-quietK;
            if(tension!=null){tension.volume=Mathf.MoveTowards(tension.volume,pursuing?.55f*MusicVolume:0,Time.unscaledDeltaTime*(pursuing?.9f:.3f));if(!pursuing&&tension.volume<=0&&tension.isPlaying)tension.Stop();}
            if(music)music.volume=Mathf.MoveTowards(music.volume,pursuing||(d.Vehicle&&d.Vehicle.RadioAudible)?0:(d.Phase==ServicePhase.Title?.16f:.085f)*MusicVolume*qm,Time.unscaledDeltaTime*(quietK>.05f?.4f:.065f));
            bool sheltered=d.Storm&&d.Storm.Sheltered;
            if(rain){rain.volume=Mathf.MoveTowards(rain.volume,(sheltered?.045f:.17f)*qm,Time.unscaledDeltaTime*(quietK>.05f?.6f:.2f));rainFilter.cutoffFrequency=Mathf.MoveTowards(rainFilter.cutoffFrequency,sheltered?1600:18000,Time.unscaledDeltaTime*16000);}
            bool inside = d.Player == null || d.Player.InCar;
            if(wind != null) wind.volume = Mathf.MoveTowards(wind.volume, (d.InsideVilla?.012f:inside ? .035f : .13f)*qm, Time.unscaledDeltaTime * .15f);
            if(ambience != null) ambience.volume = Mathf.MoveTowards(ambience.volume, (d.InsideVilla?.018f:d.NightIndex == 2 ? .012f : inside ? .045f : .13f)*qm, Time.unscaledDeltaTime * .1f);
            if(distantDogs != null) distantDogs.volume = Mathf.MoveTowards(distantDogs.volume, (d.InsideVilla||inside ? .012f : .035f)*qm, Time.unscaledDeltaTime * .1f);
            if(room)room.volume=Mathf.MoveTowards(room.volume,(d.InsideVilla?.065f:0)*qm,Time.unscaledDeltaTime*(quietK>.05f?.2f:.06f));
            if(Hush){foreach(var src in new[]{music,rain,wind,ambience,room,distantDogs})if(src)src.volume=0;foreach(var pocket in forestPockets)pocket.volume=0;return;} // V27: the last house goes silent
            foreach(var pocket in forestPockets)pocket.volume=Mathf.MoveTowards(pocket.volume,inside||d.InsideVilla||d.Horror.Active||(d.Walter&&d.Walter.Chasing)?0:.045f,Time.unscaledDeltaTime*.025f);
            if(d.Phase==ServicePhase.Playing&&!inside&&!d.Horror.Active&&!(d.Walter&&d.Walter.Chasing)&&!d.PaperOpen){nextAtmosphere-=Time.deltaTime;if(nextAtmosphere<0){
                nextAtmosphere=Random.Range(9f,19f);var heading=Quaternion.Euler(0,Random.Range(70f,290f),0)*d.Scene.View.transform.forward;heading.y=0;
                var point=d.Scene.View.transform.position+heading.normalized*Random.Range(8f,17f);float choice=Random.value;
                At(d.InsideVilla?"taps":choice<.6f?"brush":choice<.88f?"rustle":"howl",point,d.InsideVilla?.09f:.16f);
            }}
            if(d.Phase==ServicePhase.Playing&&!inside&&!d.InputBlocked&&Time.time>brushCheck){brushCheck=Time.time+.12f;var at=d.Scene.Walker.transform.position;float moved=Vector3.Distance(at,lastBrushPosition);lastBrushPosition=at;if(moved>.06f&&moved<3&&Time.time>brushCooldown&&ServiceBrushZone.Contact(at,out var contact)){At("brush",contact,.2f);BrushEvents++;brushCooldown=Time.time+.85f;}}
        }
        void At(string name, Vector3 point, float volume)
        {
            AudioClip clip = Pick(name);
            if (clip == null) return;
            AudioSource source = Source("Recorded " + name, transform, 1);
            source.transform.position = point;
            source.clip = clip; source.volume = volume; source.Play();
            Destroy(source.gameObject, clip.length + .1f);
        }
        public void KnockAt(Vector3 position, float volume = .7f) { At("knock", position, volume); }
        public void DoorAt(Vector3 position) { At("door", position, .43f); }
        public string SurfaceAt(Vector3 position){
            var hits=Physics.RaycastAll(position+Vector3.up*.35f,Vector3.down,1.6f,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits){if(hit.collider is CharacterController)continue;var surface=hit.collider.GetComponentInParent<ServiceSurface>();if(surface)return surface.Kind;if(hit.collider is TerrainCollider)return "grass";return "stone";}return "grass";
        }
        public void Footstep(Vector3 position) {
            LastSurface=SurfaceAt(position);bool wet=d.Storm&&d.Storm.IsRaining&&!d.Storm.Covered(position);
            LastFootstepPool=wet?(LastSurface=="grass"||LastSurface=="gravel"?"wetmud":LastSurface=="stone"?"wetstone":"wood"):LastSurface;
            At(LastFootstepPool,position,LastSurface=="wood"?.12f:.19f);
            if(EchoLeft>0){EchoLeft--;StartCoroutine(EchoStep(false));}
            // V21: grass and brush brushing your legs on the same step, louder the taller it is and the faster you go
            if(d.Foliage&&LastSurface!="wood"&&LastSurface!="stone"){float depth=d.Foliage.Depth(position);if(depth>.05f){float pace=d.Player.Sprinting?1:d.Player.Running?.85f:d.Player.Crouched?.45f:.7f;var clip=Pick("grassfoley");if(clip){var s=Source("Recorded grassfoley",transform,1);s.transform.position=position+Vector3.up*.35f;s.clip=clip;s.minDistance=1.2f;s.maxDistance=14;s.pitch=Random.Range(.9f,1.1f);s.volume=Mathf.Lerp(.08f,.3f,depth)*pace;s.Play();Destroy(s.gameObject,clip.length+.1f);d.Foliage.Rustles++;}}}
        }
        public void Thunder(bool sheltered){At("thunder",d.Scene.View.transform.position+Vector3.up*5,sheltered?.19f:.43f);}
        public void MonsterFootstep(Vector3 position){
            string surface=SurfaceAt(position);
            bool wet=d.Storm&&d.Storm.IsRaining&&!d.Storm.Covered(position);
            LastMonsterFootstepPool=surface=="wood"?"monsterwood":surface=="stone"?"monsterstone":surface=="gravel"?"monstergravel":wet?"monstermud":"monstergrass";
            var clip=Pick(LastMonsterFootstepPool);if(!clip)return;
            var source=Source("Recorded monsterstep",transform,1);source.transform.position=position+Vector3.up*.15f;source.clip=clip;
            source.minDistance=2;source.maxDistance=28;source.volume=.62f;
            bool blocked=Physics.Linecast(position+Vector3.up*.65f,d.Scene.View.transform.position,out var hit,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore)&&hit.collider!=d.Scene.Walker;
            if(blocked){source.volume*=.6f;source.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=1700;}
            source.Play();MonsterSteps++;MonsterStepSurfaces.Add(surface);Destroy(source.gameObject,clip.length+.1f);
        }
        public void DogAt(Vector3 position, float volume, float pitch = 1)
        {
            dog.Stop(); dog.transform.position = position; dog.clip = Clip("dog"); dog.volume = volume; dog.pitch = pitch;
            if (dog.clip != null) dog.Play();
        }
        // V22: the bark travels with a running dog
        public void DogFollow(Vector3 position) { if (dog != null && dog.isPlaying) dog.transform.position = position; }
        public bool DogPlaying => dog != null && dog.isPlaying;
        public void StopDog() { if (dog != null && dog.isPlaying) dog.Stop(); }
        public bool EngineAudible=>engine&&engine.isPlaying&&!engine.mute;
        public int CollisionsPlayed {get;private set;}
        public int CompletionCues {get;private set;}
        public void SyncVehicleAudio(){if(engine)engine.mute=d.Phase!=ServicePhase.Playing||d.PaperOpen;if(cabin)cabin.mute=d.PaperOpen;}
        public static string LastLoad="none";public static int Loads; /* V30 r36: for the chaos hitch report */
        public int Screeches {get;private set;} /* V30 r35: the tyres when the car stops dead for a scare (CC0 recordings, ASSET-CREDITS) */
        public void Screech(Vector3 at,float speed){float k=Mathf.InverseLerp(3f,14f,speed);HorrorAt("screech",at,Mathf.Lerp(.55f,1f,k),Random.Range(.96f,1.04f));HorrorAt("skid",at,Mathf.Lerp(.25f,.55f,k));Screeches++;}
        public void CollisionAt(Vector3 position,float speed){At("collision",position,Mathf.Lerp(.38f,.95f,Mathf.Clamp01(speed/14)));CollisionsPlayed++;} // V27: a hit you hear
        public void DeliveryComplete(){var clip=Pick("complete");if(clip){cabin.PlayOneShot(clip,.28f);CompletionCues++;}}
        public void Engine(bool on) { if (on && engine.clip != null) engine.Play(); else { engine.Stop(); if (ignition) ignition.Stop(); } }
        public void EngineSpeed(float speed) { engine.volume = Mathf.Lerp(.12f, .25f, speed / 14); engine.pitch=Mathf.Lerp(.85f,1.4f,Mathf.Clamp01(speed/14)); }
        public void Ignition(bool delayed)
        {
            AudioClip clip = Clip(delayed ? "starter" : "start");
            if (clip == null) return; if (!ignition) { ignition = Source("Recorded ignition", cabin.transform, 0); ignition.loop = false; }
            ignition.Stop(); ignition.clip = clip; ignition.volume = .4f; ignition.Play();
        }
        AudioSource ignition; public bool IgnitionPlaying => ignition && ignition.isPlaying; /* V30: its own source, so a reset can cut it off */
        public void Paper() { AudioClip clip = Clip("paper"); if (clip != null) cabin.PlayOneShot(clip, .2f); }
        public void HorrorAt(string clip,Vector3 position,float volume){At(clip,position,volume);}
        public void Muffled(string clip,Vector3 at,float vol,float pitch,float cutoff){var c=Pick(clip);if(!c)return;var s=Source("Recorded "+clip,transform,1);s.transform.position=at;s.clip=c;s.volume=vol;s.pitch=pitch;s.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=cutoff;s.Play();Destroy(s.gameObject,c.length/Mathf.Max(.1f,pitch)+.1f);}
        // V30 (Outlast / Alien: Isolation): on the walk back to the car, steps behind you a beat after each of yours
        public int EchoLeft;public int Echoes {get;private set;} float echoDist;
        public void StartEcho(int steps){EchoLeft=steps;echoDist=9f;}
        public void EchoLast(){StartCoroutine(EchoStep(true));}
        System.Collections.IEnumerator EchoStep(bool last){yield return new WaitForSeconds(last?.45f:Random.Range(.16f,.24f));if(d.Player.InCar||d.Horror.Active||d.Phase!=ServicePhase.Playing)yield break;
            var w=d.Scene.Walker.transform.position;var mv=d.Scene.Walker.velocity;mv.y=0;var f=d.Scene.View.transform.forward;f.y=0;var back=mv.sqrMagnitude>.04f?-mv.normalized:-(f.sqrMagnitude>.001f?f.normalized:Vector3.forward);var side=Vector3.Cross(Vector3.up,back);
            var at=w+back*echoDist+side*Random.Range(-.8f,.8f);if(Physics.Raycast(at+Vector3.up*3f,Vector3.down,out var hit,8f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore))at=hit.point;
            string pool=d.NightIndex==0?"leaves":SurfaceAt(at)=="gravel"?"monstergravel":(d.Storm&&d.Storm.IsRaining)?"monstermud":"monstergrass";
            At(pool,at,.15f);Echoes++;echoDist=Mathf.Max(5.5f,echoDist-.35f);}
        // V27: a clip from a pool, for sources that play it themselves (the jumpscare, the ambience)
        public AudioClip Pool(string name)=>Pick(name);
        public bool Hush;
        public void HorrorAt(string clip,Vector3 position,float volume,float pitch){var c=Pick(clip);if(!c)return;var s=Source("Recorded "+clip,transform,1);s.transform.position=position;s.clip=c;s.volume=volume;s.pitch=pitch;s.Play();Destroy(s.gameObject,c.length/Mathf.Max(.1f,pitch)+.1f);}
        // V27 redo: a sound far off in the dark (an owl up in the trees, the horn). The ordinary sources fall silent at 42 m,
        // which left the 60 m horn unheard; these carry to 160 m and keep a little of themselves in both ears.
        public int Fars {get;private set;} public AudioSource LastFar {get;private set;}
        public void Far(string clip,Vector3 position,float volume,float pitch){var c=Pick(clip);if(!c)return;var s=Source("Recorded "+clip,transform,.8f);s.minDistance=12;s.maxDistance=160;s.transform.position=position;s.clip=c;s.volume=volume;s.pitch=pitch;s.Play();Destroy(s.gameObject,c.length/Mathf.Max(.1f,pitch)+.1f);Fars++;LastFar=s;}
        public void SilenceThreat(){foreach(var source in GetComponentsInChildren<AudioSource>())if(source.name=="Recorded breath"||source.name=="Recorded growl"||source.name=="Recorded reveal"||source.name=="Recorded monsterstep"){source.Stop();Destroy(source.gameObject);}}
        public void Pursuit(bool on){pursuing=on;if(on&&tension.clip!=null&&!tension.isPlaying){tension.time=tension.clip.name=="Anxiety"?Random.Range(0f,40f):Mathf.Min(12,tension.clip.length*.15f);tension.Play();}}
    }
}
