using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
namespace ServiceGameV2 {
 // V30 (playtest: "make player achievements"): offline achievements in the manner of Steam's - a card slides in at the top
 // right when one is earned, and the title menu lists them all. Earned ones are kept in PlayerPrefs (the tests and the chaos
 // run keep their own keys). Everything is read from what the game already counts, so nothing else has to call in.
 public sealed class ServiceAchievements:MonoBehaviour {
  public struct Def{public string Id,Name,Desc;public Def(string i,string n,string d){Id=i;Name=n;Desc=d;}}
  public static readonly Def[] All={
   new Def("first","Process Server","Leave your first papers."),
   new Def("night1","Thursday","File the first night's report."),
   new Def("night2","Sunday","File the second night's report."),
   new Def("finale","Last Call","See the third night through to the end."),
   new Def("escape","Floor It","Outrun it to the car."),
   new Def("caught","Should Have Run","Get caught."),
   new Def("watcher","Don't Turn Around","Stand still until the footsteps stop."),
   new Def("stairs","Frozen","Meet it on Bell's stairs."),
   new Def("mirror","Objects in Mirror","See what stands behind the car."),
   new Def("lightning","Lightning Strikes","Catch it in the lightning."),
   new Def("linger","High Beams","Watch it stand in your headlights."),
   new Def("rex","Good Boy","Pet Rex."),
   new Def("radio","Dead Air","Turn on the radio."),
   new Def("walter","Don't Ask About the Dog","Take Walter's way on night two."),
   new Def("reader","Paper Trail","Read a page someone left behind."),
   new Def("casefile","Case File","Fill the clipboard with every note."),
   new Def("truth","Come Home","Read enough of the route's papers to learn the whole truth."),
   new Def("all","Night Shift","Earn every other achievement."),
  };
  static ServiceAchievements inst;
  ServiceDirector d;readonly HashSet<string> got=new HashSet<string>();readonly Queue<Def> pending=new Queue<Def>();bool loaded;float nextPoll,toastT=-1;int closedFrame=-9,openedFrame=-9;
  RectTransform toast;Text tName,tDesc,listCount;GameObject list;readonly List<(Text name,Text desc,Image box)> rows=new List<(Text,Text,Image)>();
  Font osd,body;AudioSource ui;AudioClip chime;
  public static int Unlocks {get;private set;}
  public static bool ListOpen=>inst&&((inst.list&&inst.list.activeSelf)||Time.frameCount<=inst.closedFrame+1);
  public static bool ToastShowing=>inst&&inst.toastT>=0;
  public static bool Has(string id)=>inst&&inst.got.Contains(id);
  public static int Count=>inst?inst.got.Count:0;
  public static void Forget(string id){if(!inst)return;inst.got.Remove(id);PlayerPrefs.DeleteKey(inst.Prefix+id);} /* tests */
  public static void CloseList(){if(inst&&inst.list&&inst.list.activeSelf){inst.list.SetActive(false);inst.closedFrame=Time.frameCount;}}
  public static void OpenList(){if(!inst)return;inst.Refresh();inst.list.SetActive(true);inst.openedFrame=Time.frameCount;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
  static void Boot(){if(inst)return;var g=new GameObject("Service achievements");DontDestroyOnLoad(g);inst=g.AddComponent<ServiceAchievements>();}
  string Prefix=>d&&d.IsSmoke?"SERVICE.test.ach.":d&&d.IsChaos?"SERVICE.chaos.ach.":"SERVICE.ach.";
  void Start(){osd=Resources.Load<Font>("Fonts/VT323-Regular");body=Resources.Load<Font>("Fonts/Barlow-Regular");chime=Resources.Load<AudioClip>("Audio/V20/ui/confirm");
   ui=gameObject.AddComponent<AudioSource>();ui.playOnAwake=false;ui.spatialBlend=0;ui.ignoreListenerPause=true;ui.volume=.5f;Build();}
  void Unlock(Def a){if(!got.Add(a.Id))return;PlayerPrefs.SetInt(Prefix+a.Id,1);PlayerPrefs.Save();Unlocks++;pending.Enqueue(a);}
  void Try(string id,bool cond){if(!cond||got.Contains(id))return;foreach(var a in All)if(a.Id==id){Unlock(a);return;}}
  void Poll(){
   var h=d.Horror;
   Try("first",d.Docket!=null&&d.Docket.Any(e=>e.Result!=ServiceResult.Pending));
   Try("night1",d.ReachedNight>=1);Try("night2",d.ReachedNight>=2);Try("finale",d.Phase==ServicePhase.Finished);
   Try("escape",h&&h.Phase==PursuitPhase.Escaped);Try("caught",h&&h.Caught);Try("linger",h&&h.LingerStanding);
   Try("watcher",d.Notice==ServiceScript.LookAwaySurvived);
   Try("stairs",d.Scenes&&d.Scenes.Freezes>0);Try("reader",d.Scenes&&d.Scenes.ReadablesRead>0);
   Try("mirror",d.Omens&&d.Omens.BrakeFigures>0);Try("lightning",d.Omens&&d.Omens.GlimpseFlashes>0);
   Try("rex",d.Life&&d.Life.Pets>0);Try("radio",d.Vehicle&&d.Vehicle.RadioOn);Try("walter",d.CorrellBranch);
   Try("casefile",d.Story&&d.Story.Known.Count>=ServiceScript.Notes29.Length);
   Try("truth",d.Phase==ServicePhase.Finished&&d.Scenes&&d.Scenes.TrueEnding);
   Try("all",got.Count>=All.Length-1);}
  void Update(){
   if(!d)d=FindAnyObjectByType<ServiceDirector>();
   if(!loaded&&d&&Time.frameCount>3){loaded=true;got.Clear();foreach(var a in All)if(PlayerPrefs.GetInt(Prefix+a.Id,0)==1)got.Add(a.Id);}
   if(loaded&&d&&Time.unscaledTime>=nextPoll){nextPoll=Time.unscaledTime+.25f;if(d.Phase!=ServicePhase.Title)Poll();}
   // the card: slides in at the top right, holds, slides out; one at a time
   if(toastT<0&&pending.Count>0&&toast){var a=pending.Dequeue();tName.text=a.Name.ToUpperInvariant();tDesc.text=a.Desc;toastT=0;toast.gameObject.SetActive(true);if(chime&&!(d&&d.IsSmoke&&!d.IsTour))ui.PlayOneShot(chime,.6f);}
   if(toastT>=0){toastT+=Time.unscaledDeltaTime;float k=toastT<.35f?toastT/.35f:toastT<4.6f?1f:Mathf.Max(0f,1f-(toastT-4.6f)/.35f);
    toast.anchoredPosition=new Vector2(Mathf.Lerp(430f,-24f,Mathf.SmoothStep(0,1,k)),-64f);if(toastT>5f){toastT=-1;toast.gameObject.SetActive(false);}}
   // the list (from the title menu): any of Esc, Enter, Space, Backspace or a click closes it
   if(list&&list.activeSelf&&Time.frameCount>openedFrame+1){var k=Keyboard.current;var m=Mouse.current;
    if((k!=null&&(k.escapeKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame||k.backspaceKey.wasPressedThisFrame))||(m!=null&&m.leftButton.wasPressedThisFrame)){list.SetActive(false);closedFrame=Time.frameCount;}}
  }
  // ---------- the UI (1280x720 reference, origin top-left)
  RectTransform Area(Transform parent,string name,Vector2 pos,Vector2 size){var g=new GameObject(name,typeof(RectTransform));var t=g.GetComponent<RectTransform>();t.SetParent(parent,false);t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);t.anchoredPosition=new Vector2(pos.x,-pos.y);t.sizeDelta=size;return t;}
  Image Img(Transform parent,Vector2 pos,Vector2 size,Color c){var i=Area(parent,"Surface",pos,size).gameObject.AddComponent<Image>();i.color=c;i.raycastTarget=false;return i;}
  Text Txt(Transform parent,Vector2 pos,Vector2 size,string s,int fs,Font f,Color c){var t=Area(parent,"Words",pos,size).gameObject.AddComponent<Text>();t.font=f;t.text=s;t.fontSize=fs;t.color=c;t.alignment=TextAnchor.UpperLeft;t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;t.raycastTarget=false;return t;}
  static readonly Color amber=new Color(.86f,.62f,.24f,1),white=new Color(.93f,.93f,.89f,1),dim=new Color(.45f,.45f,.43f,1),faint=new Color(.32f,.32f,.31f,1);
  void Build(){
   var o=new GameObject("Achievements UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));o.transform.SetParent(transform,false);var canvas=o.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=95;
   var sc=o.GetComponent<CanvasScaler>();sc.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;sc.referenceResolution=new Vector2(1280,720);sc.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
   toast=new GameObject("Achievement card",typeof(RectTransform)).GetComponent<RectTransform>();toast.SetParent(o.transform,false);toast.anchorMin=toast.anchorMax=toast.pivot=new Vector2(1,1);toast.sizeDelta=new Vector2(400,88);toast.anchoredPosition=new Vector2(430,-64);
   Img(toast,Vector2.zero,new Vector2(400,88),new Color(.06f,.065f,.075f,.95f));Img(toast,Vector2.zero,new Vector2(6,88),amber);
   Txt(toast,new Vector2(22,10),new Vector2(370,22),"ACHIEVEMENT UNLOCKED",18,osd,amber);tName=Txt(toast,new Vector2(22,30),new Vector2(370,30),"",28,osd,white);tDesc=Txt(toast,new Vector2(22,62),new Vector2(370,22),"",15,body,new Color(.75f,.75f,.72f,1));
   toast.gameObject.SetActive(false);
   var lr=new GameObject("Achievements list",typeof(RectTransform)).GetComponent<RectTransform>();lr.SetParent(o.transform,false);lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=lr.offsetMax=Vector2.zero;list=lr.gameObject;
   {var bg=lr.gameObject.AddComponent<Image>();bg.color=new Color(0,0,0,.93f);bg.raycastTarget=true;}
   var frame=Area(lr,"Achievements page",Vector2.zero,new Vector2(1280,720));frame.anchorMin=frame.anchorMax=frame.pivot=new Vector2(.5f,.5f);frame.anchoredPosition=Vector2.zero;
   Txt(frame,new Vector2(58,34),new Vector2(400,40),"■ ACHIEVEMENTS",34,osd,white);Txt(frame,new Vector2(96,70),new Vector2(900,90),"ACHIEVEMENTS",72,osd,white);listCount=Txt(frame,new Vector2(100,150),new Vector2(600,30),"",22,osd,amber);
   for(int i=0;i<All.Length;i++){int col=i<9?0:1,row=i<9?i:i-9;float x=col==0?100:668,y=196+row*54;
    var box=Img(frame,new Vector2(x,y+8),new Vector2(14,14),faint);var n=Txt(frame,new Vector2(x+28,y),new Vector2(520,28),All[i].Name.ToUpperInvariant(),24,osd,dim);var ds=Txt(frame,new Vector2(x+28,y+26),new Vector2(520,22),All[i].Desc,15,body,faint);rows.Add((n,ds,box));}
   Txt(frame,new Vector2(100,676),new Vector2(600,24),"ESC   BACK",18,osd,dim);
   foreach(var t in frame.GetComponentsInChildren<Text>(true))if(!t.font)t.font=osd;
   list.SetActive(false);
  }
  void Refresh(){if(!d)d=FindAnyObjectByType<ServiceDirector>();if(d&&!loaded){loaded=true;got.Clear();foreach(var a in All)if(PlayerPrefs.GetInt(Prefix+a.Id,0)==1)got.Add(a.Id);}
   listCount.text=got.Count+" / "+All.Length+"  EARNED";
   for(int i=0;i<rows.Count;i++){bool on=got.Contains(All[i].Id);rows[i].name.color=on?white:dim;rows[i].desc.color=on?new Color(.75f,.75f,.72f,1):faint;rows[i].box.color=on?amber:faint;}}
 }
}
