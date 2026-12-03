using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ServiceGameV2
{
    public enum ServicePhase { Title, Playing, Paused, Report, Finished }
    public enum ServiceResult { Pending, Served, LeftAtDoor, Unable }
    [Serializable] public sealed class DocketEntry
    {
        public int Property;
        public string Address, Case;
        public ServiceResult Result;
        public DocketEntry(int property, string address, string brief) { Property = property; Address = address; Case = brief; }
    }

    public sealed class ServiceDirector : MonoBehaviour
    {
        public CountyScene Scene { get; private set; }
        public ServicePlayer Player { get; private set; }
        public ServiceAudio Audio { get; private set; }
        public ServiceHUD HUD { get; private set; }
        public ServiceHorror Horror {get;private set;}
        public ServiceStorm Storm {get;private set;}
        public ServicePresentation Presentation {get;private set;}
        public readonly List<DocketEntry> Docket = new List<DocketEntry>();
        public ServicePhase Phase { get; private set; } = ServicePhase.Title;
        public int NightIndex { get; private set; }
        public int EnvironmentChanges { get; private set; }
        public bool PaperOpen, MapOpen, EndedEarly, OdometerFrozen;
        public float TripMiles { get; private set; }
        public string Notice { get; private set; } = "";
        // V19: the handwritten note currently held up to read (property index), or -1.
        public int NoteOpen { get; private set; } = -1;
        public string Date => new[] { "OCTOBER 01", "OCTOBER 04", "OCTOBER 09" }[NightIndex];
        public string LongDate => new[] { "Thursday, October 1st, 1998", "Sunday, October 4th, 1998", "Friday, October 9th, 1998" }[NightIndex];
        public string ShiftTime => new[] { "9:48 PM", "10:21 PM", "11:57 PM" }[NightIndex];
        float shiftStartedAt = -99;
        public float ShiftCardTime => Time.unscaledTime - shiftStartedAt;
        // V29: seconds of the night you have actually had control (the night-one intro alone is longer than the hints were up)
        float controlTime;public float ControlTime=>controlTime;
        public bool Busy { get; private set; }
        public ServiceVehiclePresentation Vehicle {get;private set;}
        public ServiceLife Life {get;private set;}
        public ServiceDread Dread {get;private set;}
        public ServiceTimecard Timecard {get;private set;}
        public ServiceFoliage Foliage {get;private set;}
        public ServiceRouteGuide Guide {get;private set;}
        public ServiceOmens Omens {get;private set;}
        public ServiceDialogue Dialogue {get;private set;}
        public ServiceCamcorder Camcorder {get;private set;}
        public bool BellGone;
        readonly bool[] arrived = new bool[6], inside = new bool[6]; readonly float[] nearSince = new float[6];
        bool dogLine, lightsLine, docketLine, barricadeLine, surveyLine; float depotIntroAt = -1;
        public int KnockCount {get;private set;}
        public int WhosThereCalls {get;private set;}
        public ServiceTorchExposure TorchExposure {get;private set;}
        public ServiceBooks Books {get;private set;}
        public ServiceBlink Blink {get;private set;} // V25: blink, and someone is standing there
        // V25 the Correll branch: set by a night-one reply, saved with the route; ServiceWalter runs the night-two chase
        public bool CorrellBranch {get;set;} public bool AllowBranchInTests; public int CorrellTurns {get;private set;}
        public ServiceWalter Walter {get;private set;} public string EndingText {get;private set;}
        public ServiceJumpscare Scare {get;private set;} // V27
        public ServiceStory29 Story {get;private set;} // V29: notes, recaps, who it was, June's music box
        public ServiceScenes27 Scenes {get;private set;} public ServiceAmbience27 Ambience {get;private set;} public ServiceGuideMarker27 Marker {get;private set;}
        public void Hold(bool on){Busy=on;}
        public void FinishWith(string text){EndingText=text;PlayerPrefs.Save();Busy=false;Phase=ServicePhase.Finished;SetCursor();}
        public static bool HardKnockInTests;bool bellKnockedSoft;
        public bool IsFriendly(int index)=>index==0||(index==4&&NightIndex==0);
        // V20 slow burn: night one has no monsters. Night two: Harrow's watcher, the Morrow chase, and Bell's door on the
        // walk back (armed when the papers are left in his back room). Night three: Vale.
        public bool EncounterTonight(int index){switch(index){case 3:return NightIndex==1;case 5:return NightIndex==1; /* V26: wiped feet or not (a playtester wiped them and nothing came - "wiping the feet shouldn't help") */case 1:return NightIndex==2;case 4:return false;default:return Property(index).HasEncounter;}}
        public bool IsSmoke { get; private set; }
        public bool IsTour { get; private set; }
        public bool IsChaos { get; private set; }
        public bool Focusing => (Scenes && Scenes.Glancing) || (Blink && Blink.Focusing) || lookingAtLight || (Omens && Omens.Focusing) || (Walter && Walter.Focusing) || petting || (Scenes && Scenes.Frozen); // V29: a forced look the mouse cannot pull away from
        public bool InputBlocked => Phase != ServicePhase.Playing || PaperOpen || (Horror!=null&&(Horror.Caught||Horror.ForcedLook)) || (Timecard!=null&&Timecard.Blocking);
        public bool AllResolved => Docket.Count > 0 && Docket.TrueForAll(e => e.Result != ServiceResult.Pending);
        public bool CanFinish => (AllResolved || EndedEarly) && !Horror.Active && !Horror.Caught && Player.InCar && Player.Speed < .6f && ServiceInteraction.InDepot(Scene.Car.position, Scene.Depot.position);
        readonly bool[] noticeRead = new bool[6];
        public bool NoticeRead(int index)=>index>=0&&index<6&&noticeRead[index];
        public string VisitNotes(int index)=>NoticeRead(index)?Property(index).Instructions:"Visit the address. Speak to the occupant or check for a posted notice.";
        readonly bool[] accessGranted = new bool[6];
        readonly bool[] shutByPlayer = new bool[6]; // V22: doors the player pulled shut (they may open them again)
        // V23: Morrow's doormat ("Wipe your feet. I just did the floors."). V26: on night two it makes no difference - once
        // you are in, something else wipes its feet on her mat behind you, and what comes for you upstairs comes anyway.
        public bool FeetWiped {get;private set;}bool muddySaid;Transform doormat;
        public Transform Doormat{get{if(!doormat){var p=Property(5);doormat=p?p.transform.Find("V23 doormat"):null;}return doormat;}}
        public bool CanWipeFeet{get{if(Player.InCar||Busy||FeetWiped||NoteOpen>=0||!Doormat||ResultAt(5)!=ServiceResult.Pending)return false;
            var w=Scene.Walker.transform.position;var f=w-Doormat.position;f.y=0;return f.magnitude<1.15f&&Mathf.Abs(w.y-Doormat.position.y)<.7f;}}
        IEnumerator WipeFeet(){Busy=true;var at=Doormat.position;for(int i=0;i<3;i++){Audio.HorrorAt("wipe",at,.55f);yield return new WaitForSeconds(.34f);}
            FeetWiped=true;Say(NightIndex==0?ServiceScript.WipedFeet:ServiceScript.WipedFeetAgain);yield return new WaitForSeconds(.3f);Busy=false;}
        public int SecondWipes {get;private set;}bool secondWiped;
        void SecondWipe(){if(secondWiped||NightIndex!=1||!Doormat||Player.InCar||Horror.Active||Horror.Caught||ResultAt(5)!=ServiceResult.Pending)return;
            var p=Property(5);var w=Scene.Walker.transform.position;if(!ServiceLife.Indoors(p,w))return;var f=w-Doormat.position;f.y=0;if(f.magnitude<4f)return;
            secondWiped=true;StartCoroutine(SecondWipeRun());}
        public int HouseShutDoors {get;private set;}
        IEnumerator SecondWipeRun(){SecondWipes++;if(Audio)Audio.Quiet(4f,.7f);var at=Doormat.position;if(!FeetWiped)yield return new WaitForSeconds(2.5f); /* V28: every player hears it (not only those who wiped); after the mud line */yield return new WaitForSeconds(.35f);
            // V27 ("is it implied the monster just wiped its feet on her mat?"): one heavy wet step onto the mat and a slow drag
            Audio.HorrorAt("wetmud",at,.75f,.7f);yield return new WaitForSeconds(.9f);Audio.HorrorAt("wipe",at,.7f,.62f);yield return new WaitForSeconds(1.4f);Audio.HorrorAt("woodstress",at+Vector3.up*.3f,.3f,.8f);
            yield return new WaitForSeconds(.8f);if(!Horror.Active&&!Horror.Caught)Say(ServiceScript.SecondWipe);
            {var p=Property(5);var w=Scene.Walker.transform.position;var f=w-p.OpeningCentre;f.y=0; /* V30: the door you came in by eases shut - you are in with it (it bangs open again when it comes) */
             if((!IsSmoke||IsTour)&&Life&&Life.DoorOpenDegrees(5)>25f&&!Life.DoorMoving(5)&&ServiceLife.Indoors(p,w)&&f.magnitude>p.DoorWidth+.8f&&!Horror.Active){yield return new WaitForSeconds(1.2f);
              w=Scene.Walker.transform.position;if(!Horror.Active&&!Horror.Caught&&Life.DoorOpenDegrees(5)>25f&&ServiceLife.Indoors(p,w)&&Vector3.Dot(w-p.OpeningCentre,p.Inward)>p.DoorWidth+.3f){Audio.HorrorAt("woodstress",p.Door.position+Vector3.up,.32f,.7f);Life.OpenDoor(p,false,false,2.4f);shutByPlayer[5]=true;HouseShutDoors++;
               yield return new WaitForSeconds(2.3f);if(!Horror.Active)Audio.HorrorAt("doorslam",p.Door.position,.2f);}}}}
        void MuddyCheck(){if(muddySaid||FeetWiped||NightIndex>1||!Doormat||Player.InCar)return;var p=Property(5);if(!ServiceLife.Indoors(p,Scene.Walker.transform.position))return;
            var f=Scene.Walker.transform.position-p.OpeningCentre;f.y=0;if(f.magnitude<2.2f)return;muddySaid=true;Say(ServiceScript.MuddyFloor);}
        public bool ShutByPlayer(int i)=>i>=0&&i<6&&shutByPlayer[i];
        public void DoorOpenedByItself(int i){if(i>=0&&i<6)shutByPlayer[i]=false;}
        public int DoorsShut {get;private set;}
        public bool AccessGranted(int index)=>index>=0&&index<accessGranted.Length&&accessGranted[index];
        readonly float[] linger = new float[6], unseen = new float[6]; bool stallArmed;
        readonly bool[] changed = new bool[6], dogHeard = new bool[6];
        readonly ServiceResult[] lastResults = new ServiceResult[6];
        readonly Quaternion[] doorRest = new Quaternion[6];
        readonly Quaternion[][] curtainRest = new Quaternion[6][];
        Vector3 lastCarPosition;
        Vector3 depotStart;
        Quaternion depotRotation;
        float noticeUntil, nextDog;

        void Start()
        {
            IsSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-serviceSmoke") >= 0;
            Scene = GetComponent<CountyScene>();
            if (Scene == null || Scene.Car == null || Scene.View == null || Scene.Properties == null || Scene.Properties.Length < 3)
                throw new InvalidOperationException("Service requires the authored CountyScene references.");
            depotStart = Scene.Car.position;
            depotRotation = Scene.Car.rotation;
            for (int i = 0; i < Scene.Properties.Length; i++)
            {
                ServiceProperty p = Property(i);
                doorRest[i] = p.DoorPanel == null ? Quaternion.identity : p.DoorPanel.localRotation;
                curtainRest[i] = new Quaternion[p.Curtains == null ? 0 : p.Curtains.Length];
                for (int j = 0; j < curtainRest[i].Length; j++) curtainRest[i][j] = p.Curtains[j].transform.localRotation;
            }
            Audio = gameObject.AddComponent<ServiceAudio>();
            Audio.Initialize(this);
            Player = gameObject.AddComponent<ServicePlayer>();
            Player.Initialize(this);
            Horror=gameObject.AddComponent<ServiceHorror>();Horror.Initialize(this);
            HUD = gameObject.AddComponent<ServiceHUD>();
            HUD.Initialize(this);
            Dialogue=gameObject.AddComponent<ServiceDialogue>();Dialogue.Initialize(this);
            Camcorder=gameObject.AddComponent<ServiceCamcorder>();
            ApplyScriptText(0);
            ConfigureNight(0);
            Player.EnterCar();
            Storm=gameObject.AddComponent<ServiceStorm>();Storm.Initialize(this);
            Presentation=gameObject.AddComponent<ServicePresentation>();Presentation.Initialize(this);ServiceInstrumentText.QuietFixedFonts();Guide=gameObject.AddComponent<ServiceRouteGuide>();Guide.Initialize(this);Omens=gameObject.AddComponent<ServiceOmens>();Omens.Initialize(this);TorchExposure=gameObject.AddComponent<ServiceTorchExposure>();TorchExposure.Initialize(this);Books=gameObject.AddComponent<ServiceBooks>();Books.Initialize(this);Blink=gameObject.AddComponent<ServiceBlink>();Blink.Initialize(this);Walter=gameObject.AddComponent<ServiceWalter>();Walter.Initialize(this);Dread=gameObject.AddComponent<ServiceDread>();Dread.Initialize(this);Timecard=gameObject.AddComponent<ServiceTimecard>();Timecard.Initialize(this);Foliage=gameObject.AddComponent<ServiceFoliage>();Foliage.Initialize(this);gameObject.AddComponent<ServiceWorldEdge>().Initialize(this);
            Vehicle=gameObject.AddComponent<ServiceVehiclePresentation>();Vehicle.Initialize(this);
            Life=gameObject.AddComponent<ServiceLife>();Life.Initialize(this);
            Scare=gameObject.AddComponent<ServiceJumpscare>();Scare.Initialize(this);
            Scenes=gameObject.AddComponent<ServiceScenes27>();Scenes.Initialize(this);Story=gameObject.AddComponent<ServiceStory29>();Story.Initialize(this);
            Ambience=gameObject.AddComponent<ServiceAmbience27>();Ambience.Initialize(this);Marker=gameObject.AddComponent<ServiceGuideMarker27>();Marker.Initialize(this);
            SetCursor();
            IsSmoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-serviceSmoke") >= 0;
            IsChaos = !IsSmoke && Array.IndexOf(Environment.GetCommandLineArgs(), "-serviceChaos") >= 0;if(Story)Story.Reload();if(IsChaos)gameObject.AddComponent<ServiceV20Chaos>().Run(this);
            if(IsSmoke){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-serviceSurvey")>=0)gameObject.AddComponent<ServiceV19Survey>().Run(this);else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-serviceTour")>=0){IsTour=true;gameObject.AddComponent<ServiceV19Tour>().Run(this);}else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-serviceV19")>=0)gameObject.AddComponent<ServiceV19Smoke>().Run(this);else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-serviceV16")>=0)gameObject.AddComponent<ServiceV16Smoke>().Run(this);else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-serviceVisual")>=0)gameObject.AddComponent<ServiceV15VisualSmoke>().Run(this);else gameObject.AddComponent<ServiceV5Smoke>().Run(this);}
        }

        public ServiceProperty Property(int index)
        {
            foreach (ServiceProperty p in Scene.Properties) if (p.Index == index) return p;
            throw new InvalidOperationException("Missing ServiceProperty " + index);
        }

        void Update()
        {
            if (Scene == null || Player == null) return;
            if (Phase == ServicePhase.Playing && !(Timecard && Timecard.Blocking) && !PaperOpen) controlTime += Time.unscaledDeltaTime; // V29 (review): only while the hints can be seen
            if (Pressed(Key.Escape))
            {
                if(HUD&&HUD.Back())return;
                // V21: a paused game resumes first (to the clipboard if it was open), then Esc closes the clipboard.
                if (Phase == ServicePhase.Paused) Resume();
                else if (Scenes&&(Scenes.PageOpen||Scenes.ClosedFrame==Time.frameCount)) { } // V28b (audit): Esc puts a page down (ServiceScenes27), it does not pause
                else if (NoteOpen >= 0) { NoteOpen = -1; Audio.Paper(); } // V22: Esc puts a held note down first
                else if (PaperOpen && !(Timecard && Timecard.Blocking)) { PaperOpen = false; SetCursor(); }
                else if (Phase == ServicePhase.Playing) Pause();
            }
            if (Phase != ServicePhase.Playing) return;
            if (ResumedFrame == Time.frameCount) return; // V30: the E or Space that resumed does not also knock, leave papers or start the car
            // V20: no drawn map. Tab takes up the clipboard, but only with the car stopped.
            if (Player.InCar && Pressed(Key.Tab) && !(Timecard && Timecard.Blocking) && !Busy && !Horror.Caught)
            {
                if (!PaperOpen && Player.Speed > 1.5f) Say(ServiceScript.NotWhileDriving);
                else ToggleDocument(false);
            }
            float distance = Vector3.Distance(lastCarPosition, Scene.Car.position);
            if (distance < 12 && !OdometerFrozen) TripMiles += distance / 1609.344f;
            lastCarPosition = Scene.Car.position;
            if (NightIndex == 2 && Scene.LateThreshold != null && Vector3.Dot(Scene.Car.position - Scene.LateThreshold.position, Scene.LateThreshold.forward) > 0)
                OdometerFrozen = true;
            ShiftLines();
            if (Scene.Odometer != null) Scene.Odometer.text = TripMiles.ToString("000.0") + " mi";
            if (Time.unscaledTime > noticeUntil) Notice = "";
            if (NoteOpen >= 0) { var np = Property(NoteOpen); if (Player.InCar || Horror.Active || Horror.Caught || np.NoticePoint == null || Vector3.Distance(Scene.View.transform.position, np.NoticePoint.position) > 3.2f) NoteOpen = -1; }
            if (!PaperOpen && !Horror.Active && !Horror.Caught) EvaluateCues(Time.deltaTime);
            if (InputBlocked || Busy || (Scenes && Scenes.FinaleRunning)) return; // V30: not the car or the torch in the finale's dark
            MuddyCheck();SecondWipe();
            if (Pressed(Key.F)) ToggleTorch();
            // E also looks over the right shoulder while sprinting, so reaching the car must not depend on releasing Shift first.
            bool nearCar = CanEnterCar;
            if (Horror!=null&&Horror.NerveActive) { if (Pressed(Key.E)) Horror.SteadyNerve(); else if (Keyboard.current!=null&&Keyboard.current.eKey.isPressed) Horror.HoldNerve(Time.deltaTime); } // V25: E holds your nerve while it stands behind you
            else if (Pressed(Key.E) && nearCar) Player.EnterCar();
            else if (Pressed(Key.E)&&!Player.InteractionSuppressed)
            {
                if (CanFinish) TryFinishShift();
                else if (Player.InCar) Player.TryExitCar();
                else if(NoteOpen>=0){NoteOpen=-1;Audio.Paper();}
                else UseOnFoot();
            }
            if (!Player.InCar)
            {
                int door = NearbyDoor();
                if (door >= 0 && Pressed(Key.R)) Attempt(door, ServiceResult.LeftAtDoor);
                int gate = NearbyProperty();
                if (gate >= 0 && Pressed(Key.U)) Attempt(gate, ServiceResult.Unable);
            }
        }

        // V21: the car is entered from outside, with a clear line to it; a door, note or table being looked at wins.
        public bool CanEnterCar=>!(Scenes&&Scenes.FinaleRunning)&&!Player.InCar&&!InsideVilla&&Vector3.Distance(Scene.View.transform.position,Scene.Car.position+Vector3.up)<3.5f&&(Horror.Active||(Walter&&Walter.Chasing)||Vector3.Dot(Scene.View.transform.forward,(Scene.Car.position+Vector3.up*.9f-Scene.View.transform.position).normalized)>.3f)&&ServiceInteraction.Clear(Scene.View.transform.position,Scene.Car.position+Vector3.up*.9f,Scene.Car,Scene.Walker.transform)&&NoteOpen<0&&NearbyNotice()<0&&NearbyKnockDoor()<0&&NearbyDoor()<0&&NearbyLeaf()<0;
        // V22: the door of a house you let yourself into, from the step outside: shut it behind you, or open it again.
        // Only at non-friendly doors (residents close their own), never while busy, reading, in an encounter or a car.
        public bool HasUseTarget=>!Player.InCar&&(NearbyNotice()>=0||NearbyKnockDoor()>=0||NearbyDoor()>=0||NearbyLeaf()>=0||(Scenes&&Scenes.CanReadPage)||CanEnterCar||CanPetDog||CanWipeFeet);
        public int NearbyLeaf(){
            if(Player.InCar||Busy||Horror.Active||Horror.Caught||NoteOpen>=0||!Life||(Dialogue&&Dialogue.Active))return -1;
            var w=Scene.Walker.transform.position;
            foreach(var e in Docket){var p=Property(e.Property);int i=p.Index;
                if(!p.DoorPanel||IsFriendly(i)||!AccessGranted(i)||Life.DoorMoving(i))continue;
                bool open=Life.DoorOpenDegrees(i)>25;if(!open&&!shutByPlayer[i]&&!(i==4&&Horror.BellShutBehindYou))continue;
                // closing an open leaf needs you clear of its sweep; a shut leaf (they all swing inward) opens from right against it
                float step=Vector3.Dot(w-p.OpeningCentre,-p.Inward);bool fromStep=step>=(open?.55f:0f)&&step<=2.6f;
                // V28: Vale's front door shuts (and opens) from her hall too, from clear of the leaf's swing - "shut the door
                // behind you" could only be done from the step outside, so every visitor broke her rule
                // V28b: and from right against it on the inside, at any house you let yourself into (a 0-1.1 m dead zone
                // just inside Vale's door gave no prompt at all; SwingDoor eases you back out of the leaf's swing)
                bool fromHall=step<-.05f&&step>=-3.1f;if(!fromStep&&!fromHall)continue;
                var flat=w-p.OpeningCentre;flat.y=0;if(flat.magnitude>3.2f)continue;
                var eye=Scene.View.transform.position;var aimAt=p.OpeningCentre+Vector3.up*Mathf.Clamp(eye.y-p.OpeningCentre.y,.9f,1.6f);
                if(!ServiceInteraction.Reachable(Scene.View,aimAt,3.2f,p.DoorPanel))continue;
                return i;}
            return -1;}
        // V23: pet Rex when he is calm and you are right by him, looking at him
        public bool CanPetDog=>Life&&!Player.InCar&&!Busy&&NoteOpen<0&&!(Dialogue&&Dialogue.Active)&&Life.DogPresent&&Life.CanPet(Scene.Walker.transform.position)&&ServiceInteraction.Reachable(Scene.View,Life.PetPoint,2.6f,Life.DogTransform);
        public bool TryPetDog(){if(!CanPetDog)return false;StartCoroutine(PetDog());return true;}
        public bool TryWipeFeet(){if(!CanWipeFeet)return false;StartCoroutine(WipeFeet());return true;}
        bool petting;
        IEnumerator PetDog(){Busy=true;petting=true;var hands=Scene.View.GetComponentInChildren<ServiceHands>();StartCoroutine(Life.Pet());
            // V26: you look down at him while your hand goes to him (it used to pet the air in front of you, at eye level)
            float t=0;bool reached=false,said=false;
            while(t<2.35f){t+=Time.deltaTime;Player.FocusOn(Life.PetLook,1-Mathf.Exp(-Time.deltaTime*6));
                if(!reached&&t>=.3f){reached=true;if(hands){hands.Play("Place");hands.ReleasePaper();}} // V26: the empty left hand comes down onto him (Reach went out to the side, out of view)
                if(!said&&t>=.75f){said=true;Say(Life.Pets>1?ServiceScript.PetRexAgain:ServiceScript.PetRex[Mathf.Clamp(NightIndex,0,ServiceScript.PetRex.Length-1)]);}
                yield return null;}
            Busy=false;petting=false;}
        public bool ToggleDoor(int i){if(NearbyLeaf()!=i)return false;StartCoroutine(SwingDoor(i));return true;}
        IEnumerator SwingDoor(int i){
            Busy=true;var p=Property(i);bool close=Life.DoorOpenDegrees(i)>25;
            var hands=Scene.View.GetComponentInChildren<ServiceHands>();if(hands)hands.Play("Push");
            // V28b: inside, within the leaf's swing (they all swing inward): step back clear of it first
            {var w=Scene.Walker.transform.position;var inward=p.Inward;inward.y=0;inward.Normalize();var along=Vector3.Cross(Vector3.up,inward);
             float step=Vector3.Dot(w-p.OpeningCentre,-inward),lat=Mathf.Abs(Vector3.Dot(w-p.OpeningCentre,along)),clear=-(p.DoorWidth+.25f);
             if(step<0f&&step>clear&&lat<p.DoorWidth*.5f+.45f){float need=step-clear,t=0;while(t<.25f){float dt=Mathf.Min(Time.deltaTime,.25f-t);t+=dt;Scene.Walker.Move(inward*(need*dt/.25f));yield return null;}
              w=Scene.Walker.transform.position;step=Vector3.Dot(w-p.OpeningCentre,-inward);if(step>-(p.DoorWidth+.05f)){Busy=false;Say("Not enough room. Step back from the door.");yield break;}}}
            if(hands&&hands.Visible)yield return new WaitForSeconds(hands.PushLead);
            if(close&&Horror&&(Horror.Active||Horror.Caught)){Busy=false;yield break;} // V28b (review): never shut your way out once it has come
            shutByPlayer[i]=close;if(close)DoorsShut++;if(Horror)Horror.DoorChanged(i,!close);
            if(!close)Audio.DoorAt(p.Door.position);
            Life.OpenDoor(p,!close,false,close?.9f:.8f);
            yield return new WaitForSeconds(close?.9f:.8f);
            if(close&&Life.DoorOpenDegrees(i)<6f)Audio.DoorAt(p.Door.position);
            Busy=false;}
        public void ToggleTorch(){ if (Scene.Flashlight == null || Player.InCar) return; Scene.Flashlight.enabled = !Scene.Flashlight.enabled; Gesture("Torch"); var click = Resources.Load<AudioClip>("Audio/V19/torch_click"); if (click) AudioSource.PlayClipAtPoint(click, Scene.View.transform.position, .45f); }
        public void ToggleDocument(bool map){if(Horror.Active||Horror.Caught){Say("No time for the map.");return;}if(map){bool close=PaperOpen&&MapOpen;MapOpen=PaperOpen=!close;}else{PaperOpen=!PaperOpen||MapOpen;MapOpen=false;}if(PaperOpen)Player.HoldVehicle();Audio.SyncVehicleAudio();SetCursor();}
        static bool Pressed(Key key) { return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame; }

        public void BeginShift(int index)
        {
            StopAllCoroutines();lookingAtLight=false;petting=false;if(!keepRun)chapterRun=false;keepRun=false;if(Mathf.Clamp(index,0,2)==0)CorrellBranch=false; // V30
            Time.timeScale = 1;
            Phase = ServicePhase.Playing;
            NightIndex = Mathf.Clamp(index, 0, 2);
            Reach(NightIndex); // V27: a night counts as reached the moment it begins (CHAPTERS)
            FeetWiped=false;muddySaid=false;secondWiped=false;bellKnockedSoft=false;if(Scare)Scare.ResetAll();if(Scenes)Scenes.ResetForShift();if(Player)Player.ResetKnocked();
            Docket.Clear();
            int[] stops=NightIndex==0?new[]{0,3,1,4,5}:NightIndex==1?new[]{0,3,1,4,5}:new[]{1,2};
            foreach(int i in stops){var property=Property(i);Docket.Add(new DocketEntry(i,property.Address,NightIndex==0?property.Brief:Prior(i,property.Brief)));}
            EndedEarly = OdometerFrozen = Busy = false;
            TripMiles = 0;
            EnvironmentChanges = 0;
            Notice = "";
            NoteOpen=-1;Array.Clear(noticeRead,0,6); Array.Clear(accessGranted,0,6); Array.Clear(shutByPlayer,0,6); Array.Clear(linger, 0, 6); stallArmed = false; Array.Clear(unseen, 0, 6);
            Array.Clear(changed, 0, 6); Array.Clear(dogHeard, 0, 6); Array.Clear(arrived, 0, 6); Array.Clear(inside, 0, 6); Array.Clear(nearSince, 0, 6); BellGone = false; ServiceDoorNote.ShowAll(NightIndex);
            dogLine = lightsLine = docketLine = barricadeLine = surveyLine = false; depotIntroAt = Time.unscaledTime + (IsSmoke && !IsTour ? 0 : 8.4f);
            if(Dialogue)Dialogue.Cancel();
            ResetResidents();
            ApplyScriptText(NightIndex);
            ConfigureNight(NightIndex);if(Life)Life.ResetForShift();if(Guide)Guide.ResetForShift();if(Omens)Omens.ResetForShift();if(Dread)Dread.ResetForShift();if(Books)Books.ResetForShift();if(Blink)Blink.ResetForShift();if(Walter)Walter.ResetForShift();ShowCorrellBlood();
            Horror.ResetEncounter();
            Player.ResetForShift(depotStart, depotRotation);
            lastCarPosition = Scene.Car.position;
            PaperOpen = true; MapOpen = false;
            nextDog = Time.time + 4;
            shiftStartedAt = IsSmoke && !IsTour ? -99 : Time.unscaledTime;
            // V21: the night opens on a typed time card (date, then the time) over black.
            if(Timecard){Timecard.Clear();if(!(IsSmoke&&!IsTour))Timecard.NightStart();}
            controlTime=0;if(Story){Story.ResetForShift();Story.BeginNight(NightIndex);}if(Ambience)Ambience.ResetForShift();if(Vehicle)Vehicle.ResetForShift();
            SetCursor();
        }

        string Prior(int index, string usual) { return lastResults[index] == ServiceResult.Unable ? "Reattempt · Previous visit: unable to serve" : usual; }

        void ConfigureNight(int night)
        {
            if (Scene.LateRoad != null) Scene.LateRoad.SetActive(night == 2);
            ServiceForestMood.Apply(Scene,night);
            if (Scene.Rain != null)
            {
                Scene.Rain.Play();
            }
            for (int i = 0; i < Scene.Properties.Length; i++)
            {
                ServiceProperty p = Property(i);
                if (p.PorchLight != null) p.PorchLight.enabled = true;
                if (p.WindowLight != null) p.WindowLight.enabled = i < 2 || night == 0;
                if (p.PostedPaper != null) p.PostedPaper.SetActive(false);
                if (p.DoorPanel != null) p.DoorPanel.localRotation = doorRest[i];
                if (p.AddressLabel != null) p.AddressLabel.gameObject.SetActive(false);
                for (int j = 0; j < curtainRest[i].Length; j++) if (p.Curtains[j] != null) p.Curtains[j].transform.localRotation = curtainRest[i][j];
            }
        }

        // V19: all narrative text comes from ServiceScript (Sources/V19/script.json).
        void ApplyScriptText(int night)
        {
            foreach (var p in Scene.Properties)
            {
                var t = ServiceScript.For(p.Index); if (t == null) continue;
                p.Brief = t.Docket; p.Instructions = t.Instructions; p.RevealLine = t.Reveal;
                if (!string.IsNullOrEmpty(t.Death)) p.DeathLine = t.Death;
                p.NoticeText = ServiceScript.Note(p.Index, night);
                if (p.NoticePoint != null && p.NoticePoint.name == "Door note") p.NoticePoint.gameObject.SetActive(!string.IsNullOrEmpty(p.NoticeText));
            }
        }

        // Inner voice at the depot, at the barricade and past the survey line, and once the docket is done.
        void ShiftLines()
        {
            if (depotIntroAt > 0 && Time.unscaledTime > depotIntroAt && !PaperOpen) { depotIntroAt = -1; Say(ServiceScript.DepotIntro[NightIndex]); }
            if (NightIndex == 2 && !barricadeLine && Scene.LateThreshold != null && Player.InCar && Vector3.Distance(Scene.Car.position, Scene.LateThreshold.position) < 38) { barricadeLine = true; Say(ServiceScript.BarricadeGone); }
            if (OdometerFrozen && !surveyLine) { surveyLine = true; Say(ServiceScript.PastTheSurvey); }
            if (AllResolved && !docketLine && !Horror.Active && !Horror.Caught && !Busy && string.IsNullOrEmpty(Notice) && !(Scenes && Scenes.FinaleRunning)) { docketLine = true; Say(ServiceScript.AllVisitsRecorded); }
        }

        void EvaluateCues(float dt)
        {
            if (Player.InCar) { Audio.StopDog(); return; }
            for (int i = 0; i < Scene.Properties.Length; i++)
            {
                ServiceProperty p = Property(i);
                float distance = Vector3.Distance(Scene.View.transform.position, p.Door.position);
                if (distance > 32) continue;
                linger[i] += dt;
                bool pending = Docket.Exists(e => e.Property == p.Index && e.Result == ServiceResult.Pending);
                /* V28b (review): the arrival line waits for a line still up (the road vision on night three) instead of being lost - not once you are in, talking, or 12 s on */if (distance < 16 && !arrived[i] && pending) { if (nearSince[i] <= 0) nearSince[i] = Time.time; var line = p.Index==0&&CorrellBranch&&NightIndex>=1?ServiceScript.WalterArrivalBranch:ServiceScript.Arrival(p.Index, NightIndex); if (line == null || inside[i] || Time.time - nearSince[i] > 12f) arrived[i] = true; else if (string.IsNullOrEmpty(Notice) && !Busy && !(Dialogue && Dialogue.Active)) { arrived[i] = true; Say(line); } }
                if (!inside[i] && pending && p.InteriorBounds.Contains(Scene.Walker.transform.position + Vector3.up * .3f) && Vector3.Dot(Scene.Walker.transform.position - p.Door.position, Outward(p)) < -0.8f && ServiceLife.UnderRoof(Scene.Walker.transform.position)) { inside[i] = true; var t = ServiceScript.For(p.Index); if (t != null && !string.IsNullOrEmpty(t.Inside) && (NightIndex == 0 || p.Index == 2 || (p.Index == 4 && NightIndex == 1))) { if (string.IsNullOrEmpty(Notice) && !Busy) Say(t.Inside); else StartCoroutine(LaterWhenClear(0f, t.Inside)); } /* V29 (frame review): not over the glance's line */ if (p.Index == 2) StartCoroutine(LaterWhenClear(7.5f, ServiceScript.ParcelInside)); }
                if (NightIndex > 0 && !stallArmed && !IsFriendly(p.Index) && !(p.Index == 4 && NightIndex == 1) && linger[i] > 24) { stallArmed = true; Player.IgnitionDelayPending = true; }
                if (i == 0 && distance > 11 && Time.time > nextDog && !(Life && Life.DogBusy) && !(CorrellBranch && NightIndex >= 1)) // V25: no dog on the branch nights
                {
                    if(Life)Life.Bark();
                    SayDogLine();
                    nextDog = Time.time + (dogHeard[i] ? 11 : 5.4f);
                    dogHeard[i] = true;
                }
                if (distance < 11 && !(Life && Life.DogBusy)) Audio.StopDog();
                if (NightIndex == 0)
                {
                    if (i == 0 && linger[i] > 3 && p.Curtains != null)
                        for (int j = 0; j < p.Curtains.Length; j++) if (p.Curtains[j] != null)
                            p.Curtains[j].transform.localRotation = curtainRest[i][j] * Quaternion.Euler(0, Mathf.Sin(Mathf.Min(linger[i] - 3, 2) * Mathf.PI) * 4, 0);
                    continue;
                }
                Vector3 target = p.PorchLight != null ? p.PorchLight.transform.position : p.Door.position + Vector3.up * 2;
                bool looking = Vector3.Dot(Scene.View.transform.forward, (target - Scene.View.transform.position).normalized) > .35f;
                unseen[i] = looking ? 0 : unseen[i] + dt;
                // V21: only out in the yard (the light is the porch's) and never in the middle of an action or a line
                if (!changed[i] && unseen[i] > 3.8f && p.PorchLight != null && !Busy && !p.InteriorBounds.Contains(Scene.Walker.transform.position + Vector3.up * .3f))
                {
                    p.PorchLight.enabled = !p.PorchLight.enabled;
                    if (p.WindowLight != null) p.WindowLight.enabled = !p.WindowLight.enabled;
                    changed[i] = true;
                    EnvironmentChanges++;
                    if (!lightsLine && distance < 26 && string.IsNullOrEmpty(Notice)) { lightsLine = true; var lamp = p.WindowLight != null ? p.WindowLight : p.PorchLight; Say(lamp.enabled ? ServiceScript.LightsChanged : ServiceScript.LightsOut); StartCoroutine(LookAtLight(lamp.transform.position, p)); } /* V30 */
                }
            }
        }

        public void SmokeAdvanceCues(float seconds) { if (IsSmoke) EvaluateCues(seconds); }
        public ServiceResult ResultAt(int index) { DocketEntry entry = Docket.Find(e => e.Property == index); return entry == null ? ServiceResult.Pending : entry.Result; }
        public int NearbyNotice(){
            if(Player.InCar||Busy||Horror.Active)return -1;
            // The note is taped to the door, next to where you knock: whichever of the two sits nearer the crosshair wins,
            // and once read the note has to be looked at squarely to pick it up again.
            var eye=Scene.View.transform;
            foreach(var entry in Docket){var p=Property(entry.Property);if(entry.Result!=ServiceResult.Pending||!p.NoticePoint||!p.NoticePoint.gameObject.activeInHierarchy||string.IsNullOrEmpty(p.NoticeText)||!ServiceInteraction.Reachable(Scene.View,p.NoticePoint.position,2.7f,p.NoticePoint.parent))continue;
             if(Life&&(Life.DoorOpenDegrees(p.Index)>25||Life.DoorMoving(p.Index)))continue; // V21: the door is open (or opening); the note went with it
             if(Vector3.Dot(eye.position-p.OpeningCentre,-p.Inward)<0f)continue; // V28b: the note is on the outside face
             float aim=Vector3.Dot(eye.forward,(p.NoticePoint.position-eye.position).normalized);
             if(noticeRead[p.Index]&&aim<.975f)continue;
             if(!AccessGranted(p.Index)&&p.KnockPoint&&p.DoorPanel&&ServiceInteraction.Reachable(Scene.View,p.KnockPoint.position,2.4f,p.DoorPanel)&&Vector3.Dot(eye.forward,(p.KnockPoint.position-eye.position).normalized)>aim+.004f)continue;
             return p.Index;}
            return -1;
        }
        public void CloseNote(){NoteOpen=-1;}
        static Vector3 Outward(ServiceProperty p){var o=p.Door.position-p.InteriorBounds.center;o.y=0;return o.sqrMagnitude<.01f?p.Door.forward:o.normalized;}
        public void ReadNotice(int index){if(NearbyNotice()!=index)return;noticeRead[index]=true;NoteOpen=index;Notice="";Audio.Paper();}
        public int NearbyKnockDoor(){
            if(Player.InCar)return -1;
            foreach(var entry in Docket){var p=Property(entry.Property);if(entry.Result==ServiceResult.Pending&&!AccessGranted(p.Index)&&p.DoorPanel&&p.KnockPoint&&ServiceInteraction.Reachable(Scene.View,p.KnockPoint.position,2.4f,p.DoorPanel))return p.Index;}
            return -1;
        }
        public const float TableReach=1.8f;
        // V28b (review): a paper you can read lies beside the delivery point (Vale's clipping on her desk, night three) - the one
        // you are aiming at more squarely wins, so E reads the clipping instead of leaving the papers and setting off the chase
        public bool PaperBeatsDesk(int desk){if(!(Scenes&&Scenes.CanReadPage))return false;if(desk<0)return true;if(Scenes.NearReadableRead)return false; /* V29: read once, the desk is E again */var c=Scene.View.transform;var dp=Property(desk).DeliveryPoint.position+Vector3.up*.09f;return Scenes.ReadAim>Vector3.Dot(c.forward,(dp-c.position).normalized);}
        // E on foot, away from the car: the note, the knock, the papers (or the paper you are aimed at), the door, the page, Rex, the mat
        public void UseOnFoot(){if(NearbyNotice()>=0)ReadNotice(NearbyNotice());else { int front=NearbyKnockDoor();if(front>=0)Attempt(front,ServiceResult.Served);else {int i=NearbyDoor();bool page=PaperBeatsDesk(i);if(i>=0&&!page)Attempt(i,ServiceResult.LeftAtDoor);else{int leaf=page||Scenes&&Scenes.CanReadPage?-1:NearbyLeaf();if(leaf>=0)ToggleDoor(leaf);else if(Scenes&&Scenes.CanReadPage)Scenes.ReadPage();else if(CanPetDog)StartCoroutine(PetDog());else if(CanWipeFeet)StartCoroutine(WipeFeet());}} }}
        public bool DepotIntroDone => depotIntroAt < 0;
        public int NearbyDoor(){
            if(Player.InCar)return -1;
            foreach(var e in Docket){var p=Property(e.Property);if(e.Result==ServiceResult.Pending&&AccessGranted(e.Property)&&!IsFriendly(e.Property)&&p.DeliveryPoint&&ServiceInteraction.Reachable(Scene.View,p.DeliveryPoint.position+Vector3.up*.09f,TableReach,null))return e.Property;}
            return -1;
        }
        public int NearbyProperty()
        {
            if (Player.InCar) return -1;
            foreach (DocketEntry e in Docket)
                if (e.Result == ServiceResult.Pending && (Property(e.Property).InteriorBounds.Contains(Scene.Walker.transform.position+Vector3.up*.3f) || Vector3.Distance(Scene.View.transform.position, Property(e.Property).Gate.position) < 13 || Vector3.Distance(Scene.View.transform.position, Property(e.Property).Door.position) < 18)) return e.Property;
            return -1;
        }

        public void Attempt(int index, ServiceResult result)
        {
            if (Phase != ServicePhase.Playing || Busy || Horror.Active || Horror.Caught || ResultAt(index) != ServiceResult.Pending) return;
            if (index == 2 && NightIndex == 2 && result == ServiceResult.LeftAtDoor && ResultAt(1) == ServiceResult.Pending) { Say(ServiceScript.Route9NotYet); return; } /* V30 (flow hunt): the finale ended the game with Vale skipped */
            DocketEntry entry = Docket.Find(e => e.Property == index);
            if (entry == null) return;
            ServiceProperty p = Property(index);
            if(result==ServiceResult.Served){if(NearbyKnockDoor()==index)StartCoroutine(Knock(entry,p));return;}
            if(result==ServiceResult.LeftAtDoor&&(!AccessGranted(index)||IsFriendly(index))){Say(ServiceScript.KnockFirst);return;}
            if(p.HasEncounter && EncounterTonight(index) && !IsFriendly(index) && result!=ServiceResult.Unable){
                if(NearbyDoor()!=index)return;
                StartCoroutine(Place(entry,p,true));return;
            }
            if (result == ServiceResult.LeftAtDoor) { StartCoroutine(Place(entry,p,false)); return; }
            entry.Result = result;
            Say(ServiceScript.NoContact);
        }
        // V21: leaving the papers is the hand's doing. The player holds still while the left hand brings the papers down;
        // at the moment it lets go (PlaceLead) the copy slides from just under the view onto its clear patch of the table,
        // lands with the paper sound, and only then does the house answer (the line, the docket, the encounter).
        public float PlaceSlide=.32f;
        IEnumerator Place(DocketEntry entry,ServiceProperty p,bool encounter){
            Busy=true;int index=p.Index;int captures=Horror.Captures;
            // a capture (or anything that reset the house) while the hand is busy cancels the delivery
            bool Interrupted()=>Horror.Caught||Horror.Captures!=captures||entry.Result!=ServiceResult.Pending;
            var hands=Scene.View.GetComponentInChildren<ServiceHands>();if(hands)hands.Play("Place");
            if(hands&&hands.Visible)yield return new WaitForSeconds(hands.PlaceLead);
            if(hands)hands.ReleasePaper();
            if(Interrupted()){Busy=false;yield break;}
            if(p.PostedPaper){
                var paper=p.PostedPaper;var tr=paper.transform;paper.SetActive(true);ServicePaperPlacement.Settle(paper,Scene.View.transform.position);
                Vector3 endP=tr.position;Quaternion endR=tr.rotation;
                if(hands&&hands.Visible){
                    // from just below the bottom of the frame, where the hand took the papers, onto the table
                    var cam=Scene.View.transform;var cx=Scene.View;float half=Mathf.Tan(cx.fieldOfView*.5f*Mathf.Deg2Rad);
                    var flat=Vector3.ProjectOnPlane(endP-cam.position,Vector3.up);float reach=Mathf.Clamp(flat.magnitude*.55f,.35f,.8f);
                    Vector3 startP=cam.position+cam.forward*reach-cam.up*(reach*half*1.25f);
                    if(startP.y<endP.y+.05f)startP.y=endP.y+.05f;
                    Quaternion startR=Quaternion.AngleAxis(-28,Vector3.Cross(Vector3.up,(endP-cam.position).normalized))*endR;
                    for(float t=0;t<PlaceSlide;t+=Time.deltaTime){float k=t/PlaceSlide;float e=1-(1-k)*(1-k)*(1-k);
                        tr.SetPositionAndRotation(Vector3.Lerp(startP,endP,e)+Vector3.up*Mathf.Sin(k*Mathf.PI)*.04f,Quaternion.Slerp(startR,endR,e));yield return null;}
                    tr.SetPositionAndRotation(endP,endR);
                }
            }
            Busy=false;
            if(Interrupted()){if(p.PostedPaper)p.PostedPaper.SetActive(false);yield break;}
            if(Phase!=ServicePhase.Playing&&Phase!=ServicePhase.Paused)yield break;
            entry.Result=ServiceResult.LeftAtDoor;Audio.Paper();PapersPlaced++;
            if(encounter){if(index==3&&Scenes)yield return Scenes.HarrowBuildup(p);/* V28b (review): out of his house during the build-up (or in the car) - it does not start behind a driver */if(!Horror.Active&&!Horror.Caught&&!(index==3&&(Player.InCar||!ServiceLife.Indoors(p,Scene.Walker.transform.position)))){if(Scenes&&Scenes.PageOpen)Scenes.PutDown();Horror.Begin(index);}yield break;}
            if(index==2&&NightIndex==2&&Scenes){Scenes.Finale(p);yield break;} // V27: the last house - the ending
            if (index == 4 && NightIndex == 1 && !(Scenes && Scenes.BellKept)) Horror.ArmReturnAmbush(); // V28: not twice in a night
            if (!p.HasEncounter && !IsFriendly(index) && NightIndex > 0 && !string.IsNullOrEmpty(p.RevealLine))
            {
                Audio.KnockAt(p.SoundPoint != null ? p.SoundPoint.position : p.Door.position, .35f);
                Say(p.RevealLine);
            }
            else { Audio.DeliveryComplete(); Say(ServiceScript.EnvelopeLeft); }
        }
        public int PapersPlaced {get;private set;}

        ServiceResidents residents;
        IEnumerator Knock(DocketEntry entry, ServiceProperty p)
        {
            Busy = true;
            KnockCount++;
            var hands=Scene.View.GetComponentInChildren<ServiceHands>();if(hands)hands.Play("Knock");
            if(hands&&hands.Visible)yield return new WaitForSeconds(hands.KnockLead);
            // V27 ("note said knock hard but I knocked the same strength"): at Bell's on night one the first knock is not
            // heard; the next is a hard one - louder, and twice
            bool bellHard=entry.Property==4&&NightIndex==0&&(!IsSmoke||HardKnockInTests);
            if(bellHard&&!bellKnockedSoft){bellKnockedSoft=true;Audio.KnockAt(p.Door.position,.45f);yield return new WaitForSeconds(2.4f);Narrate(ServiceScript.BellKnockSoft);Busy=false;yield break;}
            if(bellHard){Audio.KnockAt(p.Door.position,1f);yield return new WaitForSeconds(.32f);Audio.KnockAt(p.Door.position,1f);}else
            Audio.KnockAt(p.Door.position);
            yield return new WaitForSeconds(1.2f);
            accessGranted[p.Index]=true;
            if (IsFriendly(entry.Property))
            {
                if(p.WindowLight)p.WindowLight.enabled=true;
                // V23: somebody calls out from inside before the door opens ("Who's there?"), with a cough at the door
                var call=entry.Property==0&&CorrellBranch&&NightIndex>=1?ServiceScript.WalterCallBranch:ServiceScript.WhosThere(entry.Property,NightIndex);
                if(!string.IsNullOrEmpty(call)&&Dialogue){Audio.HorrorAt("voiceinside",p.Door.position+Vector3.up*1.5f+p.Inward*2.5f,.55f);yield return new WaitForSeconds(.45f);
                    yield return Dialogue.Run(ServiceScript.Resident(entry.Property),new[]{new ServiceDialogue.Step(call)});WhosThereCalls++;}
                Audio.DoorAt(p.Door.position);
                Narrate("A floorboard creaks beyond the door.");
                if(!residents)residents=FindAnyObjectByType<ServiceResidents>();if(residents)residents.Answer(p,true);
                if(Life)Life.OpenDoor(p,true);
                // V21: the resident waits back in the hall until the leaf is open, then steps up into the doorway.
                float answerWait=0;while(answerWait<2.6f&&residents&&!residents.InDoorway(p.Index)){answerWait+=Time.deltaTime;yield return null;}
                if(Notice=="A floorboard creaks beyond the door.")ClearNotice(); // V29b: not still up with them in the doorway
                yield return new WaitForSeconds(.25f);
                if(entry.Property==0&&CorrellBranch&&NightIndex>=1){yield return CorrellTurn(entry,p);Busy=false;yield break;}
                var talk=ServiceScript.Doorstep(entry.Property,NightIndex);
                if(entry.Property==0&&Life)Life.Hush(); // V22: "Rex, hush."
                // V25: night one at Walter's, "Somebody ought to do something about that dog." starts the Correll branch
                int stepNo=0;System.Action<int> picked=pick=>{if(entry.Property==0&&NightIndex==0&&stepNo==0&&pick==2&&(!IsSmoke||AllowBranchInTests))CorrellBranch=true;stepNo++;};
                if(talk.HasValue&&Dialogue)yield return Dialogue.Run(talk.Value.speaker,talk.Value.steps,picked);
                string after=talk.HasValue?talk.Value.after:"";
                entry.Result = ServiceResult.Served;
                if(hands)hands.Play("Give");
                if(hands&&hands.Visible)yield return new WaitForSeconds(hands.GiveLead);
                Audio.Paper();
                if(entry.Property==0)Audio.DeliveryComplete();
                // V21: they step back clear of the leaf before shutting it.
                if(residents)yield return residents.StepBack(p);
                if(Life)Life.OpenDoor(p,false);
                Audio.DoorAt(p.Door.position);
                if(!string.IsNullOrEmpty(after))Narrate(after);
                yield return new WaitForSeconds(.7f);if(residents)residents.Answer(p,false);
            }
            else if (NightIndex > 0)
            {
                yield return new WaitForSeconds(.75f);
                Audio.KnockAt(p.SoundPoint != null ? p.SoundPoint.position : p.Door.position + p.Door.forward * .6f, .52f);
            }
            else
            {
                // V21: let the silence land before the latch gives.
                Say(ServiceScript.NoAnswer);
                yield return new WaitForSeconds(2.2f);
                if (Phase != ServicePhase.Playing) { Busy = false; yield break; }
            }
            if(!IsFriendly(entry.Property)&&p.DoorPanel){if(hands)hands.Play("Push");if(hands&&hands.Visible)yield return new WaitForSeconds(hands.PushLead);if(Life)Life.OpenDoor(p,true);Narrate(NoticeRead(p.Index)?ServiceScript.LatchGivesNoteRead:ServiceScript.LatchGives);}
            Busy = false;
        }

        // V25 night two at Walter's when you told him to do something about the dog
        // V28 ("dog owner was a pain - both options will definitely kill you"): the two replies are a real choice now. Hand
        // him the papers and go, and he lets you (the door shuts; he is still behind it). Ask what he did to Rex and he comes
        // out after you. Your own eyes warn you first.
        public int CorrellSpared {get;private set;}
        IEnumerator CorrellTurn(DocketEntry entry,ServiceProperty p){int pick=-1;
            if(Dialogue){yield return Dialogue.Run("You",new[]{new ServiceDialogue.Step(ServiceScript.WalterTell)});
                yield return Dialogue.Run(ServiceScript.Resident(0),new[]{new ServiceDialogue.Step(ServiceScript.WalterTurnLine1,ServiceScript.WalterTurnChoices,ServiceScript.WalterTurnReplies)},k=>pick=k);}
            entry.Result=ServiceResult.Served;CorrellTurns++;
            if(!residents)residents=FindAnyObjectByType<ServiceResidents>();
            if(pick!=1){CorrellSpared++;var hands=Scene.View.GetComponentInChildren<ServiceHands>();if(hands)hands.Play("Give");if(hands&&hands.Visible)yield return new WaitForSeconds(hands.GiveLead);Audio.Paper();
                if(residents)yield return residents.StepBack(p);if(Life)Life.OpenDoor(p,false);Audio.DoorAt(p.Door.position);Narrate(ServiceScript.WalterSpared);if(Story)Story.Survived(0);
                yield return new WaitForSeconds(.7f);if(residents)residents.Answer(p,false);yield break;}
            if(Dialogue)yield return Dialogue.Run(ServiceScript.Resident(0),new[]{new ServiceDialogue.Step(ServiceScript.WalterTurnLine2),new ServiceDialogue.Step(ServiceScript.WalterTurnLine3)});
            if(Dread)Dread.Pulse(.7f);Say(ServiceScript.WalterRun);
            if(Walter)Walter.Begin(residents);}
        void ShowCorrellBlood(){var p=Property(0);var blood=p?p.transform.Find("V25 blood"):null;if(blood)blood.gameObject.SetActive(CorrellBranch&&NightIndex>=1);}
        // V25: a route that ends early, with its own epilogue (Walter reached you)
        public void EndWith(string text,Vector3 lookAt){StartCoroutine(EndRoutine(text,lookAt));}
        // V27: an ending that opens with a jumpscare - whoever has you in your face, then black, then the epilogue
        public void EndWithScare(string text,Transform figure,string voice,float pitch){StartCoroutine(EndScare(text,figure,voice,pitch));}
        IEnumerator EndScare(string text,Transform figure,string voice,float pitch){Busy=true;if(Scare){Scare.Play(figure,ServiceJumpscare.HeadOf(figure),voice,pitch,1.25f,.9f);Scare.HoldBlack();float t=0;while(Scare.Playing&&!Scare.Black&&t<4){t+=Time.deltaTime;yield return null;}}
            yield return new WaitForSeconds(.6f);EndingText=text;PlayerPrefs.Save();Busy=false;Phase=ServicePhase.Finished;SetCursor();yield return new WaitForSeconds(.4f);if(Scare)Scare.ReleaseBlack();}
        IEnumerator EndRoutine(string text,Vector3 lookAt){Busy=true;float t=0;while(t<1.6f){t+=Time.deltaTime;if(Player)Player.GlanceAt(lookAt,false);yield return null;}
            EndingText=text;PlayerPrefs.Save();Busy=false;Phase=ServicePhase.Finished;SetCursor();} // V27: an ending no longer wipes the saved night ("it deleted the save")
        // V21: the copy appears on the table when the hand lets go of it, not while the hand is still carrying it in.
        void Gesture(string name){var hands=Scene.View.GetComponentInChildren<ServiceHands>();if(hands)hands.Play(name);}
        void ResetResidents(){if(!residents)residents=FindAnyObjectByType<ServiceResidents>();if(residents)residents.ResetAll();}
        public void SayDogLine(){if(!dogLine&&string.IsNullOrEmpty(Notice)){dogLine=true;Say(ServiceScript.DogBarks);}}
        // V27: long enough to read (it read like a skip at 18 characters a second); a narrated action ("He takes the
        // envelope and shuts the door.") is drawn in italics in another colour so it is not taken for your own voice
        public bool NoticeIsAction {get;private set;}
        public void Say(string text) { if (string.IsNullOrEmpty(text)) return; Notice = text; NoticeIsAction = false; noticeUntil = Time.unscaledTime + Mathf.Clamp(1.8f + text.Length * .068f, 3.6f, 9.5f); }
        public void ClearNotice(){Notice="";noticeUntil=0;}
        public void Narrate(string text) { if (string.IsNullOrEmpty(text)) return; Say(text); NoticeIsAction = true; }
        public void RetryVilla(){RetryProperty(1);}
        public void RetryProperty(int index){if(index>=0&&index<6)shutByPlayer[index]=false;var entry=Docket.Find(e=>e.Property==index);if(entry!=null)entry.Result=IsFriendly(index)?ServiceResult.Served:ServiceResult.Pending;if(Property(index).PostedPaper)Property(index).PostedPaper.SetActive(false);Busy=false;PaperOpen=MapOpen=false;accessGranted[index]=true;if(Life)Life.OpenDoor(Property(index),true);Player.IgnitionDelayPending=false;}
        public void RequestEarlyFinish() { if (Phase == ServicePhase.Playing) { EndedEarly = true; PaperOpen = false; Say(ServiceScript.RouteClosedEarly); SetCursor(); } }
        // V30: a light changed in a house you are walking up to - your eyes go to it a moment (not in the car, not mid-scene)
        bool lookingAtLight; public int LightLooks {get;private set;}
        public bool FreeToLook => !(IsSmoke && !IsTour) && !Busy && !LookBlocked; /* V30 r37: on foot, nothing else holding the view */
         bool LookBlocked => Player.InCar || Horror.Active || Horror.Caught || (Dialogue && Dialogue.Active) || (Walter && Walter.Chasing) || (Scenes && (Scenes.FinaleRunning || Scenes.Frozen || Scenes.PageOpen)) || NoteOpen >= 0 || PaperOpen || (Timecard && Timecard.Blocking);
        Vector3? LampAim(Vector3 at, ServiceProperty house) { var v = Scene.View.transform.position; var dir = at - v; float best = float.MaxValue; RaycastHit first = default; bool any = false; foreach (var h in Physics.RaycastAll(v, dir.normalized, dir.magnitude, ~((1 << 8) | (1 << 9) | (1 << 10)), QueryTriggerInteraction.Ignore)) { if (h.transform.IsChildOf(Scene.Walker.transform)) continue; if (h.distance < best) { best = h.distance; first = h; any = true; } } if (!any) return at; if (!house) return null; var b = house.InteriorBounds; b.Expand(3f); if (first.transform.IsChildOf(house.transform) || b.Contains(first.point)) return first.point + (v - first.point).normalized * .05f; return null; } /* V30 r37b: the lamp is indoors - its house front must be in sight, not another house */
         IEnumerator LookAtLight(Vector3 at, ServiceProperty house = null) { var aim = LampAim(at, house); if ((IsSmoke && !IsTour) || Busy || LookBlocked || aim == null) yield break; at = aim.Value; LightLooks++; Hold(true); lookingAtLight = true; float t = 0, on = 0;
            while (t < 4f && on < 1.8f && Phase == ServicePhase.Playing && !(Horror.Active || (Walter && Walter.Chasing) || (Scenes && Scenes.FinaleRunning))) { t += Time.deltaTime; Player.ScareLook(at, ServicePlayer.EaseBlend(t, 3f), 26f, 5f); if (Player.OnTarget(at, 5f)) on += Time.deltaTime; yield return null; } lookingAtLight = false; Hold(false); }
        IEnumerator Later(float seconds, string line) { yield return new WaitForSeconds(seconds); if (Phase == ServicePhase.Playing && !Horror.Active) Say(line); }
        // V29 (review): Route 9's second line waits for June (and any line up) instead of cutting her name off; dropped if never clear
        IEnumerator LaterWhenClear(float seconds, string line) { yield return new WaitForSeconds(seconds); float w = 0; while (w < 15f && (Busy || (Blink && Blink.Running) || !string.IsNullOrEmpty(Notice))) { w += Time.deltaTime; yield return null; }
            if (Phase == ServicePhase.Playing && !Horror.Active && !Busy && string.IsNullOrEmpty(Notice)) Say(line); }
        public bool TryFinishShift()
        {
            if (!CanFinish || Busy) return false;
            foreach (DocketEntry e in Docket) lastResults[e.Property] = e.Result;
            SaveRoute();
            Phase = ServicePhase.Report;
            PaperOpen = false;
            if(Timecard)Timecard.NightEnd();
            Player.StopEngine();
            Audio.StopDog();
            SetCursor();
            return true;
        }
        public void NextShift() { if (NightIndex < 2) { keepRun = true; BeginShift(NightIndex + 1); } else { Phase = ServicePhase.Finished; SetCursor(); } }
        public bool InsideVilla {get {if(Player==null||Player.InCar)return false;return Array.Exists(Scene.Properties,p=>p.InteriorBounds.Contains(Scene.Walker.transform.position+Vector3.up*.3f));}}
        string SavePrefix=>IsSmoke?"SERVICE.test.":IsChaos?"SERVICE.chaos.":"SERVICE.v5.";
        public bool HasSavedRoute=>PlayerPrefs.HasKey(SavePrefix+"night");
        public int ReachedNight=>Mathf.Clamp(PlayerPrefs.GetInt(SavePrefix+"reached",0),0,2);
        void Reach(int night){if(night>ReachedNight){PlayerPrefs.SetInt(SavePrefix+"reached",night);PlayerPrefs.Save();}}
        // V27 CHAPTERS: start any night already reached, fresh (the route's own save is left as it is)
        bool chapterRun,keepRun;public bool ChapterRun=>chapterRun; // V30: a chapter never writes over the saved route ("Your saved route is kept")
        public void RestartNight(){keepRun=true;BeginShift(NightIndex);}
        public void StartChapter(int night){chapterRun=keepRun=true;EndingText=null;CorrellBranch=false;if(Story)Story.BeginChapter();Array.Clear(lastResults,0,lastResults.Length);BeginShift(Mathf.Clamp(night,0,ReachedNight));}
        void SaveRoute(){Reach(Mathf.Min(2,NightIndex+1));if(chapterRun&&Story)Story.CommitChapter();if(NightIndex<2&&!chapterRun){if(Story)Story.Commit();PlayerPrefs.SetInt(SavePrefix+"night",NightIndex+1);PlayerPrefs.SetInt(SavePrefix+"correll",CorrellBranch?1:0);for(int i=0;i<6;i++)PlayerPrefs.SetInt(SavePrefix+"result"+i,(int)lastResults[i]);}PlayerPrefs.Save();} // V27: the last night stays saved too
        public void ContinueRoute(){EndingText=null;if(Story)Story.ContinueRoute();CorrellBranch=PlayerPrefs.GetInt(SavePrefix+"correll",0)==1;for(int i=0;i<6;i++)lastResults[i]=(ServiceResult)PlayerPrefs.GetInt(SavePrefix+"result"+i,0);BeginShift(Mathf.Clamp(PlayerPrefs.GetInt(SavePrefix+"night",0),0,2));}
        public void NewRoute(){EndingText=null;CorrellBranch=false;if(Story)Story.ResetRoute();PlayerPrefs.DeleteKey(SavePrefix+"correll");PlayerPrefs.DeleteKey(SavePrefix+"night");Array.Clear(lastResults,0,lastResults.Length);PlayerPrefs.Save();BeginShift(0);}
        public void SaveOptions(){if(IsSmoke||IsChaos)return;PlayerPrefs.SetFloat("SERVICE.volume",Audio.Volume);PlayerPrefs.SetFloat("SERVICE.music",Audio.MusicVolume);PlayerPrefs.SetFloat("SERVICE.sensitivity",Player.Sensitivity);PlayerPrefs.SetFloat("SERVICE.motion",Player.CameraMotion);PlayerPrefs.SetFloat("SERVICE.blur",Player.MotionBlurAmount);if(Storm)Storm.Save();PlayerPrefs.Save();}
        void OnApplicationFocus(bool focused){if(IsChaos)return;if(!focused&&!IsSmoke&&Phase==ServicePhase.Playing)Pause();}
        public void Pause() { if (Phase != ServicePhase.Playing) return; Phase = ServicePhase.Paused; Time.timeScale = 0; SetCursor(); }
        public int ResumedFrame = -1;
        public void Resume() { if (Phase != ServicePhase.Paused) return; Phase = ServicePhase.Playing; Time.timeScale = 1; ResumedFrame = Time.frameCount; SetCursor(); }
        public void Title() { StopAllCoroutines(); lookingAtLight = false; petting = false; Busy = false; if(Scenes)Scenes.ResetForShift(); /* V28b (review): the finale or the stair freeze no longer runs on at the title */ if(Timecard)Timecard.Clear(); if(Story)Story.ResetForShift(); if(Blink)Blink.ResetForShift(); if(Omens)Omens.ResetForShift(); if(Walter)Walter.ResetForShift(); if(Ambience)Ambience.ResetForShift(); if(Vehicle)Vehicle.ResetForShift(); if(Scare)Scare.ResetAll(); /* V30 */ /* V29 (review): June's scene and her music box stop at the title */ if(Dread)Dread.ResetForShift(); ResetResidents(); if(Life)Life.ResetForShift(); if(Vehicle)Vehicle.ResetRadio(); if(Dialogue)Dialogue.Cancel(); Phase = ServicePhase.Title; PaperOpen = MapOpen = false; Time.timeScale = 1; Player.ResetForShift(depotStart, depotRotation); ConfigureNight(0); /* V30 (audio hunt): the torch lit the title shots; the house mix played at the title */ Horror.ResetEncounter(); SetCursor(); }
        public void SetCursor() { bool locked = Phase == ServicePhase.Playing && !PaperOpen && !IsSmoke; Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked; }
        void OnDestroy() { if(Audio&&Player)SaveOptions();AudioListener.pause=false;Time.timeScale = 1; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}








