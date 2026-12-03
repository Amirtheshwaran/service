using UnityEngine;
using UnityEngine.InputSystem;

namespace ServiceGameV2
{
    public sealed class ServicePlayer : MonoBehaviour
    {
        public bool InCar { get; private set; }
        public bool EngineRunning { get; private set; }
        public bool IsStarting { get; private set; }
        public bool IgnitionDelayPending;
        public bool FailedIgnition {get;private set;}
        public bool OnStairs {get;private set;}
        public float HorizontalSpeed {get;private set;}
        float nextCollision;
        ServiceRoadCorridor roads;readonly bool[] saidPark=new bool[6];
        public int KerbContacts {get;private set;}
        public bool OnCorridor=>roads==null||roads.Excess(s.Car.position)<=.5f;
        public ServiceRoadCorridor Roads=>roads;
        public string LastVehicleObstruction {get;private set;}
        public float Speed => Mathf.Abs(speed);
        public float Sensitivity = .095f;
        public float SmokeThrottle, SmokeSteering;
        public bool SmokeBrake;
        public bool Braking { get; private set; } /* V30: the brake lights */
        public float Throttle { get; private set; }
        float stopHold,zoomUntil,slamUntil; public static float ZoomFov=40f,ZoomMin=14f,ZoomFrame=2f,SlamRate=26f,SlamHold=1.3f;float zoomTo=40f,zoomMin=99f;Vector3 zoomAt;float carYaw0,carPitch0;bool carRestore,scareCall;public static float LookEaseUntil; /* V30 r37c */ public bool LookEasing=>Time.time<zoomUntil+1.2f;bool slammed;public int ScareLooks {get;private set;} public static System.Action<string> ScareNote; /* V30 r36: tours log each look */ public int Slams {get;private set;} public bool Zooming=>Time.time<zoomUntil; public bool Slamming=>Time.time<slamUntil; /* V30 r35: scare zoom + hard stop */ /* V30: an S-stop holds the car while the thing stands in the mirror */
        public float FovPull; /* V30: 0 = none; otherwise the field of view the game is easing to (the glance at the mirror) */
        public float SteeringInput=>steer;
        public float SignedSpeed=>speed;
        float steer, acceleration, previousSpeed;
        Quaternion wheelRest;
        public Vector2 SmokeWalk;public Vector2 SmokeMouse; // V29: a test mouse, honoured like the real one (and locked out the same way)
        public bool SmokeSprint;
        public int SmokeLookBack;
        public bool SmokeCrouch, SmokeJump;
        public bool Crouched { get; private set; }
        public float CameraMotion=.65f, MotionBlurAmount=.16f;
        public float VerticalSpeed=>gravity;
        float gait, motionBlend, landing, lastVertical, groundedUntil, jumpUntil;
        UnityEngine.Rendering.Universal.MotionBlur blur;
        public float LookBackAngle=>lookBack;
        float lookBack;
        public static float ResolveLookBack(bool running,bool car,bool blocked,bool left,bool right)=>!running||car||blocked||left==right?0:left?-155:155;
        float LookBackTarget=>ResolveLookBack(Running,InCar,d.InputBlocked,d.IsSmoke?SmokeLookBack<0:Keyboard.current!=null&&Keyboard.current[Key.Q].isPressed,d.IsSmoke?SmokeLookBack>0:Keyboard.current!=null&&Keyboard.current[Key.E].isPressed&&!d.HasUseTarget); /* V30: E at a door while sprinting knocks */
        public bool InteractionSuppressed=>LookBackTarget!=0||Mathf.Abs(lookBack)>1;
        // V22: stamina - see Sources/V22/patch_stamina.py. Running = Shift with forward input; Sprinting = running with breath.
        public const float SprintSpeed=5.5f,WindedSpeed=3.8f,WalkSpeed=3.25f,CrouchSpeed=1.55f; // V27: out of breath is a stagger, not a sprint ("when you run out of breath you can still sprint??")
        public float Stamina {get;private set;}=1;
        public bool Winded {get;private set;}
        public int WindedCount {get;private set;}
        public bool SmokeEndlessStamina;
        float lastInputY,exertedAt;
        bool ShiftHeld=>d.IsSmoke?SmokeSprint:Keyboard.current!=null&&Keyboard.current[Key.LeftShift].isPressed;
        public bool Running=>!InCar&&!Crouched&&ShiftHeld&&lastInputY>.3f;
        public bool Sprinting=>Running&&!Winded;
        public void GiveAdrenaline(float floor){Stamina=Mathf.Max(Stamina,floor);if(Stamina>=.3f)Winded=false;}
        public void SmokeSetStamina(float v){if(d.IsSmoke){Stamina=Mathf.Clamp01(v);Winded=Stamina<=0;}}
        void RefillStamina(){Stamina=1;Winded=false;exertedAt=-99;}
        void TickStamina(float dt){
            if(SmokeEndlessStamina){Stamina=1;Winded=false;return;}
            bool exerting=!InCar&&!d.InputBlocked&&Sprinting&&HorizontalSpeed>1f;
            if(exerting){Stamina-=dt*((d.Horror!=null&&d.Horror.Active)||(d.Walter&&d.Walter.Chasing)?.1f:1f/6f);exertedAt=Time.time;if(Stamina<=0){Stamina=0;if(!Winded){Winded=true;WindedCount++;}}}
            else if(Time.time-exertedAt>.5f){float rate=InCar||d.InputBlocked?.5f:HorizontalSpeed<.2f?.35f:Running?.12f:.2f;Stamina=Mathf.Min(1,Stamina+rate*dt);}
            if(Winded&&Stamina>=.3f)Winded=false;
        }
        ServiceDirector d;
        CountyScene s;
        float yaw, pitch, speed, gravity, footstep, startAt;
        bool torch=true, walked;
        int fullMask;

        public void Initialize(ServiceDirector director)
        {
            d = director; s = d.Scene; roads=new ServiceRoadCorridor(s);
            if(!d.IsSmoke)Sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat("SERVICE.sensitivity",.095f),.03f,.2f);
            wheelRest=s.SteeringWheel.localRotation;
            fullMask = s.View.cullingMask | (1 << 8);
            if(!d.IsSmoke){CameraMotion=PlayerPrefs.GetFloat("SERVICE.motion",.65f);MotionBlurAmount=PlayerPrefs.GetFloat("SERVICE.blur",.16f);}
            var volume=GetComponentInChildren<UnityEngine.Rendering.Volume>();
            if(volume){var profile=volume.profile;if(!profile.TryGet(out blur))blur=profile.Add<UnityEngine.Rendering.Universal.MotionBlur>(true);blur.mode.Override(UnityEngine.Rendering.Universal.MotionBlurMode.CameraOnly);blur.intensity.Override(MotionBlurAmount);blur.clamp.Override(.035f);}
            s.View.nearClipPlane = .035f;
            {var block=new GameObject("V21 parked body (walker blocker)");block.layer=8;block.transform.SetParent(s.Car,false);var box=block.AddComponent<BoxCollider>();box.center=new Vector3(0,.78f,0);box.size=new Vector3(1.44f,1.3f,3.6f);if(s.CarBody)Physics.IgnoreCollision(s.CarBody,box);}
            s.View.fieldOfView = 68;
        }

        void Update()
        {
            if (s == null || d.Phase != ServicePhase.Playing) return;
            if (IsStarting && !d.PaperOpen && Time.time >= startAt) { IsStarting = false; EngineRunning = true; d.Audio.Engine(true); }
            TickStamina(Time.deltaTime);
            if (d.InputBlocked || d.Scare && d.Scare.Playing) { HoldVehicle(); return; } // V27: the jumpscare owns the view
            Vector2 look = d.Focusing ? Vector2.zero : d.IsSmoke ? SmokeMouse : Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue();
            if(carRestore&&look.sqrMagnitude>.5f)carRestore=false;float backTarget=LookBackTarget;
            if(backTarget==0&&Mathf.Abs(lookBack)<5)yaw += look.x * Sensitivity;
            pitch = Mathf.Clamp(pitch - look.y * Sensitivity, InCar ? -35 : -65, InCar ? 48 : 70);
            if (InCar)
            {
                yaw = Mathf.Clamp(yaw, -100, 100);
                s.View.transform.localRotation = Quaternion.Euler(Mathf.Clamp(pitch,-35,48)+11, yaw, 0);
                if (Pressed(Key.Space) && Time.frameCount != d.ResumedFrame) StartEngine();
                UpdateGauges();
                float throttle = d.IsSmoke ? SmokeThrottle : Axis(Key.S, Key.W);
                if (Mathf.Abs(throttle) > .1f && !EngineRunning && !IsStarting) StartEngine();
                Drive(throttle, d.IsSmoke ? SmokeSteering : Axis(Key.A, Key.D));
            }
            else
            {
                s.Walker.transform.rotation = Quaternion.Euler(0, yaw, 0);
                lookBack=Mathf.MoveTowards(lookBack,backTarget,720*Time.deltaTime);
                s.View.transform.localRotation = Quaternion.Euler(pitch, lookBack, 0);
                bool held = d.Busy || (d.Dialogue && d.Dialogue.Active);
                Walk(held ? Vector2.zero : d.IsSmoke ? SmokeWalk : new Vector2(Axis(Key.A, Key.D), Axis(Key.S, Key.W)), !held);
            }
            d.Audio.EngineSpeed(Speed);
        }

        static bool Pressed(Key key) { return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame; }
        static float Axis(Key negative, Key positive)
        {
            if (Keyboard.current == null) return 0;
            return (Keyboard.current[positive].isPressed ? 1 : 0) - (Keyboard.current[negative].isPressed ? 1 : 0);
        }

        void Drive(float throttle, float steering)
        {
            steer=Mathf.MoveTowards(steer,steering,Time.deltaTime*(Mathf.Abs(steering)<.1f?3.3f:2.2f));
            s.SteeringWheel.localRotation=wheelRest*Quaternion.Euler(0,0,-steer*110);
            
            bool brake=d.IsSmoke?SmokeBrake:Keyboard.current!=null&&Keyboard.current[Key.LeftShift].isPressed;
            // Opposite pedal input brakes first; reversal starts only after reaching rest.
            bool opposing=Mathf.Abs(speed)>.12f&&throttle*speed<0;
            if(opposing)stopHold=Mathf.Sign(throttle);else if(throttle*stopHold<=.1f)stopHold=0;
            bool holding=!opposing&&stopHold!=0&&throttle*stopHold>.1f&&d.Omens&&d.Omens.BrakeShowing;bool slam=Time.time<slamUntil||(slammed&&Time.time<zoomUntil); /* V30 r35: stopped dead and held while you look */
            Braking=(brake||opposing||holding)&&(EngineRunning||IsStarting);Throttle=throttle;
            float target=!EngineRunning||brake||opposing||holding||slam?0:throttle*(throttle>0?14:3.5f);
            float rate=slam?SlamRate:brake?14:opposing||holding?9:Mathf.Abs(throttle)<.1f?2.1f:3.3f;
            speed=Mathf.MoveTowards(speed,target,rate*Time.deltaTime);
            acceleration=Mathf.Lerp(acceleration,(speed-previousSpeed)/Mathf.Max(.001f,Time.deltaTime),1-Mathf.Exp(-Time.deltaTime*5));previousSpeed=speed;
            float wheelAngle=steer*Mathf.Lerp(29,15,Mathf.InverseLerp(3,14,Speed));
            float yawRate=speed/2.5f*Mathf.Tan(wheelAngle*Mathf.Deg2Rad)*Mathf.Rad2Deg;
            if(Mathf.Abs(yawRate)>.01f){var turned=Quaternion.Euler(0,yawRate*Time.deltaTime,0)*s.Car.rotation;if(YawBlocked(turned)&&yawBlockedFor<1.2f){yawBlockedFor+=Time.deltaTime;speed=Mathf.MoveTowards(speed,0,2*Time.deltaTime);LastVehicleObstruction="Turning clearance";}else{s.Car.rotation=turned;if(!YawBlocked(turned))yawBlockedFor=0;}}else yawBlockedFor=0;
            gravity=s.CarBody.isGrounded?-2:Mathf.Max(-20,gravity-20*Time.deltaTime);
            Vector3 before=s.Car.position;
            float impactSpeed=Speed;
            Vector3 travel=s.Car.forward*speed*Time.deltaTime;
            // V22: the road, the drive pull-offs and the depot yard only (ServiceRoadCorridor) - a soft kerb, never a trap:
            // the leading end may not move further out of the corridor; it slides along the edge and bleeds speed instead.
            if(roads!=null&&travel.sqrMagnitude>1e-8f&&roads.Excess(before)<8){
                var lead=before+s.Car.forward*(speed>=0?1.5f:-1.5f);float e0=roads.Excess(lead);float e1=roads.Excess(lead+travel,out var outward);
                if(e1>0&&e1>e0-1e-4f){
                    bool driveEnd=roads.LastAtDriveEnd;int prop=roads.LastProperty;
                    var slide=travel-outward*Mathf.Max(0,Vector3.Dot(travel,outward));
                    if(slide.sqrMagnitude>1e-10f&&roads.Excess(lead+slide)>Mathf.Max(0,e0)+1e-3f)slide=Vector3.zero;
                    float kept=slide.magnitude/travel.magnitude;travel=slide;
                    // nose (or tail) square to the kerb but steering away from it: creep, so the wheels can swing it round
                    // (a dead stop left no speed to turn with - a three-point turn on the lane sat still for 12 s, V22 tour)
                    var right=s.Car.right;right.y=0;bool away=kept<.3f&&Mathf.Abs(steer)>.2f&&Mathf.Abs(throttle)>.1f&&steer*Vector3.Dot(right.normalized,outward)<.05f;
                    if(away)speed=Mathf.MoveTowards(speed,Mathf.Sign(throttle)*1.3f,30f*Time.deltaTime);
                    else speed=Mathf.MoveTowards(speed,0,(kept<.3f?30f:(1-kept)*18f+1.5f)*Time.deltaTime);
                    if(Mathf.Abs(speed)>5f)speed=Mathf.MoveTowards(speed,Mathf.Sign(speed)*5f,10*Time.deltaTime);
                    if(kept>.3f){var along=slide.normalized*(speed>=0?1:-1);along.y=0;if(along.sqrMagnitude>.01f){float yaw=Quaternion.LookRotation(along).eulerAngles.y;s.Car.rotation=Quaternion.RotateTowards(s.Car.rotation,Quaternion.Euler(0,yaw,0),(1-kept)*30*Time.deltaTime);}}
                    LastVehicleObstruction="Kerb";KerbContacts++;
                    if(driveEnd&&prop>=0&&prop<6&&!saidPark[prop]&&string.IsNullOrEmpty(d.Notice)){saidPark[prop]=true;d.Say(ServiceScript.ParkAndWalk);}
                }
            }
            bool estate=d.Scene.Properties.BlocksVehicle(before,before+travel,1.35f);
            bool solid=Physics.BoxCast(before+Vector3.up*.85f,new Vector3(.78f,.42f,1.85f),travel.sqrMagnitude>1e-10f?travel.normalized:(speed<0?-s.Car.forward:s.Car.forward),out var hit,s.Car.rotation,travel.magnitude+.06f,~((1<<8)|(1<<9)|(1<<10)),QueryTriggerInteraction.Ignore);
            if(solid&&KnockDown(hit,travel))solid=false; // V27: a mailbox goes over instead of stopping the car dead
            var collision=s.CarBody.Move((estate||solid?Vector3.zero:travel)+Vector3.up*gravity*Time.deltaTime);
            bool side=(collision&CollisionFlags.Sides)!=0;
            if(side&&!estate&&!solid&&travel.sqrMagnitude>1e-6f){
                // A glancing contact (fence, kerb, verge) scrapes along and bleeds speed; only a real stop ends the motion.
                var moved=s.Car.position-before;moved.y=0;float kept=moved.magnitude/travel.magnitude;
                if(kept>.45f){speed=Mathf.MoveTowards(speed,0,Mathf.Clamp01(1-kept)*18*Time.deltaTime);side=false;}
            }
            if(estate||solid||side){
                LastVehicleObstruction=estate?"Building clearance":solid?hit.collider.name:"Controller side contact";
                if(impactSpeed>1.2f&&Time.time>nextCollision){d.Audio.CollisionAt(s.Car.position+s.Car.forward*1.8f,impactSpeed);nextCollision=Time.time+.8f;landing=.06f;}
                speed=0;
            }
        }

        // V21: the body box (as swept by the forward BoxCast) may not swing into a pole, trunk, fence or wall. Ground and
        // road surfaces don't count, nor anything the box already overlapped before the turn.
        static readonly Collider[] turnNow=new Collider[24],turnNext=new Collider[24];float yawBlockedFor;
        bool YawBlocked(Quaternion next){
            // a slightly inset body: a corner grazing a thin post (a mailbox by a drive) is allowed, a swing into a trunk is not
            var c=s.Car.position+Vector3.up*.85f;var half=new Vector3(.64f,.38f,1.58f);int mask=~((1<<8)|(1<<9)|(1<<10));
            int n1=Physics.OverlapBoxNonAlloc(c,half,turnNow,s.Car.rotation,mask,QueryTriggerInteraction.Ignore);int n2=Physics.OverlapBoxNonAlloc(c,half,turnNext,next,mask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n2;i++){var col=turnNext[i];if(col is TerrainCollider||col.GetComponentInParent<ServiceSurface>()||col.transform.IsChildOf(s.Car))continue;bool already=false;for(int j=0;j<n1;j++)if(turnNow[j]==col){already=true;break;}if(!already)return true;}
            return false;
        }

        void Walk(Vector2 input, bool free = true)
        {
            input = Vector2.ClampMagnitude(input, 1);lastInputY=input.y;
            bool crouch=d.IsSmoke?SmokeCrouch:Keyboard.current!=null&&Keyboard.current[Key.LeftCtrl].isPressed;if(!free)crouch=Crouched;
            if(crouch)Crouched=true;
            else if(Crouched&&CanStand())Crouched=false;
            s.Walker.height=Crouched?1.12f:1.8f;s.Walker.center=new Vector3(0,s.Walker.height*.5f,0);
            OnStairs=ServiceStairZone.Contains(s.Walker.transform.position);
            // V23: jumping is allowed on and beside stairs (the old ban, plus the stair hulls, made an invisible wall)
            Vector3 move = (s.Walker.transform.right * input.x + s.Walker.transform.forward * input.y) * (Crouched?CrouchSpeed:Sprinting?SprintSpeed:Running?WindedSpeed:WalkSpeed);
            if(s.Walker.isGrounded){groundedUntil=Time.time+.1f;if(gravity<0){if(lastVertical< -4)landing=Mathf.Min(.1f,-lastVertical*.008f);gravity=-2;}}
            if(free&&(d.IsSmoke?SmokeJump:Pressed(Key.Space))){if(Stamina>=.1f)jumpUntil=Time.time+.12f;SmokeJump=false;}
            if(jumpUntil>Time.time&&groundedUntil>Time.time&&!Crouched){gravity=3.3f; /* V27: about half a metre - it was 1.7 m, enough to vault a porch rail */jumpUntil=groundedUntil=0;if(!SmokeEndlessStamina)Stamina=Mathf.Max(0,Stamina-.08f);}
            else gravity=Mathf.Max(-18,gravity-(gravity>0?20f:13f)*Time.deltaTime); /* V30 (playtest): a softer fall after the peak */
            Vector3 prior=s.Walker.transform.position;lastVertical=gravity;var flags=s.Walker.Move((move+Vector3.up*gravity)*Time.deltaTime);if((flags&CollisionFlags.Above)!=0&&gravity>0)gravity=0;
            var delta=s.Walker.transform.position-prior;delta.y=0;HorizontalSpeed=delta.magnitude/Mathf.Max(Time.deltaTime,.001f);
            motionBlend=Mathf.MoveTowards(motionBlend,input.magnitude*(s.Walker.isGrounded?1:0),Time.deltaTime*6);gait+=Time.deltaTime*(Sprinting?12:Running?10:Crouched?6:8);
            footstep -= Time.deltaTime;
            if (input.sqrMagnitude > .1f && s.Walker.isGrounded && footstep <= 0)
            {
                d.Audio.Footstep(s.Walker.transform.position);
                footstep = Crouched?.8f:Sprinting ? .32f : Running ? .4f : .53f;
            }
        }
        bool CanStand(){foreach(var hit in Physics.OverlapCapsule(s.Walker.transform.position+Vector3.up*.35f,s.Walker.transform.position+Vector3.up*1.52f,.27f,~((1<<8)|(1<<9)),QueryTriggerInteraction.Ignore))if(hit!=s.Walker&&!hit.transform.IsChildOf(s.Walker.transform))return false;return true;}
        // V27 ("I rammed a mailbox and nothing happened"): hit one at speed and it goes over with a crunch - back up next night
        readonly System.Collections.Generic.List<(Transform t,Quaternion r,Vector3 p)> knocked=new System.Collections.Generic.List<(Transform,Quaternion,Vector3)>();
        public int Knocked=>knocked.Count;
        bool KnockDown(RaycastHit hit,Vector3 travel){if(!hit.collider||Speed<2.2f)return false;var t=hit.collider.transform;while(t&&!t.name.StartsWith("V20 mailbox"))t=t.parent;if(!t)return false;
            knocked.Add((t,t.rotation,t.position));var away=travel;away.y=0;if(away.sqrMagnitude<1e-6f)away=s.Car.forward;away.Normalize();
            t.rotation=Quaternion.AngleAxis(74f,Vector3.Cross(Vector3.up,away))*t.rotation;t.position+=away*.25f;foreach(var c in t.GetComponentsInChildren<Collider>())c.enabled=false;
            d.Audio.CollisionAt(hit.point,14f);d.Audio.HorrorAt("metalrattle",hit.point,.7f);d.Audio.HorrorAt("impact",hit.point,.55f);landing=.12f;speed*=.75f;return true;}
        public void ResetKnocked(){foreach(var k in knocked)if(k.t){k.t.SetPositionAndRotation(k.p,k.r);foreach(var c in k.t.GetComponentsInChildren<Collider>())c.enabled=true;}knocked.Clear();}
        void LateUpdate(){
            if(!s)return;if(d.Scare&&d.Scare.Playing)return;bool active=d.Phase==ServicePhase.Playing&&!d.PaperOpen;
            if(blur)blur.intensity.value=active?MotionBlurAmount:0;
            if(!active)return;
            s.View.fieldOfView=Mathf.Lerp(s.View.fieldOfView,FovPull>1f&&InCar?FovPull:Time.time<zoomUntil?Mathf.Lerp(zoomTo,68f,Mathf.InverseLerp(10f,35f,Vector3.Angle(s.View.transform.forward,zoomAt-s.View.transform.position))):!InCar&&Sprinting?74:!InCar&&Running?70:68,1-Mathf.Exp(-Time.deltaTime*(FovPull>1f&&InCar?4f:Time.time<zoomUntil?5f:Time.time<zoomUntil+1.2f?2.5f:6f)));if(Time.time<zoomUntil)zoomMin=Mathf.Min(zoomMin,s.View.fieldOfView);else if(zoomMin<98f){if(ScareNote!=null)ScareNote("look over, zoomed in to "+zoomMin.ToString("F0")+" deg");zoomMin=99f;}
            if(InCar){
                if(carRestore&&Time.time>=zoomUntil){float rk=1-Mathf.Exp(-Time.deltaTime*3f);yaw=Mathf.LerpAngle(yaw,carYaw0,rk);pitch=Mathf.Lerp(pitch,carPitch0,rk);if((Mathf.Abs(Mathf.DeltaAngle(yaw,carYaw0))<.4f&&Mathf.Abs(pitch-carPitch0)<.4f)||Time.time>zoomUntil+3f)carRestore=false;} /* V30 r37c */
                float motion=CameraMotion*Mathf.Clamp01(Speed/6);
                var offset=new Vector3(-steer*motion*.018f,Mathf.Sin(Time.time*17)*motion*.0015f,-acceleration*CameraMotion*.0015f);
                {float cj=d.Dread?d.Dread.Jolt:0,cn=Time.time*31f;offset+=new Vector3(Mathf.PerlinNoise(cn,.2f)-.5f,Mathf.PerlinNoise(.7f,cn)-.5f,0)*cj*.07f*CameraMotion;}
                s.View.transform.localPosition=Vector3.Lerp(s.View.transform.localPosition,offset,1-Mathf.Exp(-Time.deltaTime*8));
                s.View.transform.localRotation=Quaternion.Euler(Mathf.Clamp(pitch,-35,48)+11+acceleration*CameraMotion*.09f,yaw,steer*motion*.65f);return;
            }
            if(d.Horror.Caught||d.Horror.ForcedLook)return;
            float amount=motionBlend*CameraMotion, bob=Mathf.Sin(gait*2)*(Sprinting?.025f:Running?.03f:.014f)*amount;
            var target=new Vector3(Mathf.Sin(gait)*.018f*amount,(Crouched?1.02f:1.65f)+bob-landing*CameraMotion,0);
            float jl=d.Dread?d.Dread.Jolt:0,tr=d.Dread?d.Dread.Tremor:0,jamp=(jl*.035f+tr*.008f)*CameraMotion,jn=Time.time*31f;
            target+=new Vector3(Mathf.PerlinNoise(jn,.2f)-.5f,Mathf.PerlinNoise(.7f,jn)-.5f,0)*jamp*2f;
            s.View.transform.localPosition=Vector3.Lerp(s.View.transform.localPosition,target,1-Mathf.Exp(-Time.deltaTime*14));
            s.View.transform.localRotation=Quaternion.Euler(pitch+Mathf.Sin(gait)*amount*.45f+(Mathf.PerlinNoise(jn,.9f)-.5f)*jl*2.4f*CameraMotion,lookBack,Mathf.Cos(gait)*amount*(Sprinting?1.15f:Running?1.35f:.45f)+(Mathf.PerlinNoise(.4f,jn)-.5f)*jl*3f*CameraMotion);landing=Mathf.MoveTowards(landing,0,Time.deltaTime*.45f);
        }

        public void StartEngine()
        {
            if (!InCar || IsStarting || EngineRunning) return;
            IsStarting = true;
            FailedIgnition=IgnitionDelayPending;startAt = Time.time + (FailedIgnition ? 3.8f : .7f);
            if(FailedIgnition)d.Say("Come on. Turn over.");
            d.Audio.Ignition(IgnitionDelayPending);
            IgnitionDelayPending = false;
        }
        public void HoldVehicle(){Braking=false;Throttle=0;stopHold=0;speed=previousSpeed=acceleration=0;HorizontalSpeed=0;UpdateGauges();}
        void UpdateGauges(){ServiceGauge.Set(s.SpeedNeedle,Mathf.Clamp01(Speed*2.237f/60));ServiceGauge.Set(s.RevNeedle,EngineRunning?Mathf.Clamp01(.14f+Speed/30):0);}
        public void StopEngine() { FailedIgnition=false; EngineRunning = IsStarting = false; speed = 0; if (d.Audio != null) d.Audio.Engine(false); }

        public void EnterCar()
        {HorizontalSpeed=0; /* V28b (review): a run into the seat is not still "moving" to the house creatures */
            Crouched=false;motionBlend=landing=0;SmokeCrouch=SmokeJump=false;
            lookBack=0;SmokeLookBack=0;
            if(!InCar&&walked&&s.Flashlight)torch=s.Flashlight.enabled;
            InCar = true;
            if(s.Cockpit)s.Cockpit.SetActive(true);
            s.Walker.enabled = false;
            s.View.transform.SetParent(s.DriverSeat, false);
            s.View.transform.localPosition = Vector3.zero;
            s.View.transform.localRotation = Quaternion.Euler(5,0,0);
            s.View.cullingMask = fullMask & ~(1 << 8);
            yaw = pitch = 0;
            if (s.Flashlight != null) s.Flashlight.enabled = false;
            d.SetCursor();
        }

        public bool TryExitCar()
        {
            if (!InCar || Speed > .8f || IsStarting) return false;
            Braking = false;
            Transform exit = ClearExit(s.ExitLeft) ? s.ExitLeft : ClearExit(s.ExitRight) ? s.ExitRight : null;
            if (exit == null) { d.Say("No room to open the door."); return false; }
            Vector3 point = exit.position;
            if (Physics.Raycast(point + Vector3.up * 2, Vector3.down, out RaycastHit ground, 6, ~(1 << 8), QueryTriggerInteraction.Ignore)) point.y = ground.point.y + .05f;
            PlaceWalker(point, s.Car.eulerAngles.y);
            StopEngine();
            return true;
        }
        bool ClearExit(Transform exit)
        {
            if (exit == null) return false;
            Vector3 p = exit.position;
            if (Physics.Raycast(p + Vector3.up * 2, Vector3.down, out RaycastHit ground, 4, ~(1 << 8), QueryTriggerInteraction.Ignore)) p.y = Mathf.Max(p.y, ground.point.y);
            return !Physics.CheckCapsule(p + Vector3.up * .42f, p + Vector3.up * 1.5f, .28f, ~(1 << 8), QueryTriggerInteraction.Ignore);
        }
        void PlaceWalker(Vector3 point, float angle)
        {
            Crouched=false;motionBlend=landing=0;SmokeCrouch=SmokeJump=false;s.Walker.height=1.8f;s.Walker.center=Vector3.up*.9f;
            lookBack=0;SmokeLookBack=0;RefillStamina();
            // Stepping out of the car restores the torch the player last had on foot (on by default).
            if(InCar&&s.Flashlight)s.Flashlight.enabled=torch;
            walked=true;
            InCar = false;
            if(s.Cockpit)s.Cockpit.SetActive(false);
            s.Walker.enabled = false;
            s.Walker.transform.position = point;
            s.Walker.transform.rotation = Quaternion.Euler(0, angle, 0);
            s.Walker.enabled = true;
            s.View.transform.SetParent(s.Walker.transform, false);
            s.View.transform.localPosition = new Vector3(0, 1.65f, 0);
            s.View.transform.localRotation = Quaternion.identity;
            s.View.cullingMask = fullMask;
            yaw = angle; pitch = gravity = 0;HorizontalSpeed=0;
            d.PaperOpen = false;
            d.SetCursor();
        }
        public void ResetForShift(Vector3 point, Quaternion rotation)
        {
            StopEngine(); IgnitionDelayPending = false; SmokeThrottle = 0; System.Array.Clear(saidPark,0,saidPark.Length); RefillStamina();
            TeleportCar(point, rotation);
            EnterCar();
            FovPull=0;stopHold=0;zoomUntil=slamUntil=0;slammed=false;carRestore=false;LookEaseUntil=0;if(s.View)s.View.fieldOfView=68; /* V30 */
        }
        public void TeleportCar(Vector3 point, Quaternion rotation)
        {
            s.CarBody.enabled = false;
            s.Car.SetPositionAndRotation(point + Vector3.up * .04f, rotation);
            s.CarBody.enabled = true;
            speed = gravity = previousSpeed = acceleration = steer = 0;
        }
        // V20: put the walker back on solid ground (world-edge safety net); works in normal play.
        public void RescueWalker(Vector3 point) { if (InCar) return; PlaceWalker(point + Vector3.up * .08f, s.Walker.transform.eulerAngles.y); }
        public void SmokePlaceWalker(Vector3 point)
        {
            if (!d.IsSmoke && !d.IsChaos) return;
            StopEngine(); PlaceWalker(point + Vector3.up * .08f, 0);
        }
        public void RestoreApproach(Vector3 point,float angle) { StopEngine(); SmokeWalk=Vector2.zero;SmokeSprint=false;PlaceWalker(point+Vector3.up*.08f,angle); }
        public void GlanceAt(Vector3 point,bool returning){
            var target=returning?s.Walker.transform.rotation*Quaternion.Euler(pitch,0,0):Quaternion.LookRotation(point-s.View.transform.position);
            s.View.transform.rotation=Quaternion.Slerp(s.View.transform.rotation,target,1-Mathf.Exp(-Time.deltaTime*(returning?14:7)));
        }
        /* V30 r35: a scare look - pulled to it and zoomed in; at the wheel above a crawl the car stops dead with a tyre screech */
        public void ScareLook(Vector3 point,float blend,float slamNear=26f,float frame=0f){if(Time.time>=zoomUntil+.4f){slammed=false;ScareLooks++;if(InCar&&!carRestore){carYaw0=yaw;carPitch0=pitch;carRestore=true;}if(ScareNote!=null&&s&&s.View)ScareNote("scare look "+ScareLooks+": "+Vector3.Distance(s.View.transform.position,point).ToString("F1")+" m, "+(InCar?"in the car at "+Speed.ToString("F1")+" m/s":"on foot"));}if(InCar&&!slammed&&s&&s.Car){var gap=point-s.Car.position;gap.y=0;if(Speed<=3f)slammed=true;else if(gap.magnitude<slamNear){slammed=true;slamUntil=Time.time+SlamHold;Slams++;if(ScareNote!=null)ScareNote("stopped dead from "+Speed.ToString("F1")+" m/s, "+gap.magnitude.ToString("F1")+" m short, screech");if(d.Audio)d.Audio.Screech(s.Car.position,Speed);}}zoomUntil=Time.time+.3f;if(s&&s.View)zoomTo=Mathf.Clamp(2f*Mathf.Atan((frame>0f?frame:ZoomFrame)/Mathf.Max(.5f,Vector3.Distance(s.View.transform.position,point)))*Mathf.Rad2Deg,ZoomMin,ZoomFov);zoomAt=point;LookEaseUntil=zoomUntil+1.2f;scareCall=true;FocusOn(point,blend);scareCall=false;}
        /* V30 r37: may a scare look take the view there - within maxAngle of where you look, and (sight) nothing in between */
        public bool OnTarget(Vector3 point,float deg){if(!s||!s.View)return false;var v=s.View.transform;return Vector3.Angle(v.forward,point-v.position)<=deg;}
        public static float EaseBlend(float t,float rate){return 1-Mathf.Exp(-Time.deltaTime*rate*Mathf.SmoothStep(.15f,1f,t/.5f));} /* V30 r37b: a turn that starts gently - no whip */
        public bool LookableAt(Vector3 point,float maxAngle,Transform allowed=null,bool sight=true){if(!s||!s.View)return false;var v=s.View.transform;Vector3 to=point-v.position,f=v.forward;to.y=0;f.y=0;return Vector3.Angle(f,to)<=maxAngle&&(!sight||ServiceInteraction.Clear(v.position,point,allowed,s.Walker.transform));}
        public void FocusOn(Vector3 point,float blend){if(!scareCall)carRestore=false;
            var offset=point-s.View.transform.position;
            if(InCar){var local=s.DriverSeat.InverseTransformDirection(offset);float ty=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg,tp=-Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg-11;yaw=Mathf.LerpAngle(yaw,Mathf.Clamp(ty,-100,100),blend);pitch=Mathf.Lerp(pitch,Mathf.Clamp(tp,-35,48),blend);return;}
            float targetYaw=Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg;
            float targetPitch=-Mathf.Atan2(offset.y,new Vector2(offset.x,offset.z).magnitude)*Mathf.Rad2Deg;
            yaw=Mathf.LerpAngle(yaw,targetYaw,blend);pitch=Mathf.Lerp(pitch,Mathf.Clamp(targetPitch,-65,70),blend); /* V29 (frame review): as far as the mouse can look - a paper right under you was out of reach at 50 */
            s.Walker.transform.rotation=Quaternion.Euler(0,yaw,0);s.View.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        public void SmokeFace(Vector3 point)
        {
            if (!d.IsSmoke) return;
            Vector3 offset=point-s.Walker.transform.position;
            yaw=Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg; pitch=0;
        }
        public void SmokeLook(float horizontal,float vertical){if(d.IsSmoke){yaw=horizontal;pitch=vertical;}}
    }
}
