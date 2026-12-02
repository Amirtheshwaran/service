using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace ServiceGameV2 {
 // V29 ("focus on making the player understand the game's story... players oblivious to games, not even looking at
 // something in situations they are supposed to"): what he knows, written down as he learns it. A NOTES page on the
 // clipboard (Tab), a "notes updated" line when something new goes in, a short recap typed on black at the depot after
 // each night, who each thing in those houses was (said once you have got away from it), and June's music box.
 public sealed class ServiceStory29:MonoBehaviour {
  ServiceDirector d;readonly List<string> known=new List<string>();readonly bool[] identified=new bool[6];
  public int Unlocks {get;private set;} public string LastUnlocked {get;private set;}="";public float NewAt {get;private set;}=-99;
  public int Identities {get;private set;} public int MusicBoxes {get;private set;} public string LastIdentity {get;private set;}="";
  public IReadOnlyList<string> Known=>known;
  string PrefsKey=>d&&d.IsSmoke?"SERVICE.test.notes29":d&&d.IsChaos?"SERVICE.chaos.notes29":"SERVICE.notes29";
  public void Initialize(ServiceDirector director){d=director;Load();}
  public void Reload(){transient=false;Load();} // V29 (review): once the director knows it is a chaos run, its own notes
  // V29 (review): a chapter picked from the title starts from that night's plain baseline and never writes over the saved
  // route's notes; continuing the route reads them back
  bool transient;readonly List<string> chapterFiled=new List<string>(); /* V30: what a chapter run has filed so far (never saved) */
  public void BeginChapter(){known.Clear();chapterFiled.Clear();NewAt=-99;transient=true;}public void CommitChapter(){chapterFiled.Clear();chapterFiled.AddRange(known);}public void ContinueRoute(){Reload();NewAt=-99;}
  // V29 (review): restarting a night or quitting to the title stops a pending "who it was" line and the music box
  public void ResetForShift(){StopAllCoroutines();fading=null;if(box)box.Stop();}

  // ---- the notes: "key|text" entries in the script, shown in the order he learned them
  public static string Text(string key){foreach(var e in ServiceScript.Notes29){int i=e.IndexOf('|');if(i>0&&e.Substring(0,i)==key)return e.Substring(i+1);}return null;}
  public bool Knows(string key)=>known.Contains(key);
  static readonly string[] Recapped={"route","sofia","photo","taps","june","cellar","devil","gate","people","home"}; /* given by the depot recaps and night starts */
  public int Explored=>known.Count(k=>System.Array.IndexOf(Recapped,k)<0); /* V30: notes found on the route itself (door, floor, five, stairs, sister, face) */
  public IEnumerable<string> Lines=>known.Select(Text).Where(t=>!string.IsNullOrEmpty(t));
  public bool Unlock(string key,bool quiet=false){if(string.IsNullOrEmpty(key)||known.Contains(key)||Text(key)==null)return false;known.Add(key);Unlocks++;LastUnlocked=key;if(!quiet)NewAt=Time.unscaledTime;return true;} // V30: saved when a report is filed (Commit)
  public bool Toast=>Time.unscaledTime-NewAt<4.5f;public void Nudge(){NewAt=Time.unscaledTime;}
  // V29 (review): a chapter's report replaces the route save - its notes become the route's then, so CONTINUE matches
  public void Commit(){transient=false;Save();}
  public void BeginNight(int night){if(transient){known.Clear();known.AddRange(chapterFiled);}else Load();NightStart(night);} // V30: a restarted night starts from what was filed
  public void ResetRoute(){transient=false;known.Clear();NewAt=-99;System.Array.Clear(identified,0,6);Save();}
  // each night starts knowing what the earlier nights' recaps said (a continued route, or a chapter picked from the title)
  public void NightStart(int night){System.Array.Clear(identified,0,6);Unlock("route",true);Unlock("sofia",true);
   if(night>=1)foreach(var k in RecapKeys(0))Unlock(k,true);if(night>=2){foreach(var k in RecapKeys(1))Unlock(k,true);Unlock("home",true);}}
  public static string[] RecapKeys(int night)=>night==0?new[]{"sofia","photo","taps"}:night==1?new[]{"cellar","devil","gate","people","june"}:new string[0];
  // the depot, after the report is filed: what he knows now, in plain words, whatever he happened to see
  public string[] Recap(int night){var lines=night==0?ServiceScript.Recap29Night1:night==1?ServiceScript.Recap29Night2:null;if(lines!=null)foreach(var k in RecapKeys(night))Unlock(k,true);return lines;}
  void Load(){known.Clear();var s=PlayerPrefs.GetString(PrefsKey,"");foreach(var k in s.Split(','))if(k.Length>0&&!known.Contains(k)&&Text(k)!=null)known.Add(k);}
  void Save(){if(transient)return;PlayerPrefs.SetString(PrefsKey,string.Join(",",known));}

  // ---- who it was: once you have got away from it (or it let you go), he says who that was in 1958
  // V29 (review): he only names it once he knows enough to - a page he has read, or what the night-two recap told him;
  // a player who has read nothing hears it at the depot instead (night one at Vale's, before any of it, says nothing)
  public void Survived(int property){if(property<0||property>5||identified[property])return;var line=IdentityLine(property);if(string.IsNullOrEmpty(line))return;
   identified[property]=true;Identities++;LastIdentity=line;StartCoroutine(SayWhenClear(line,2.6f));if(property!=0)Unlock("people");}
  string IdentityLine(int property){var lines=ServiceScript.Identity29;if(lines==null||property>=lines.Length)return null;bool cellar=Knows("cellar");
   switch(property){case 0:return lines[0]; // Walter: only what his door shows you
    case 1:return cellar||Knows("door")?(d.Horror&&d.Horror.FromShutRoom?ServiceScript.Identity29ValeRoom:lines[1]):null;
    case 3:return Knows("five")?lines[3]:null;case 4:return cellar||Knows("stairs")?lines[4]:null;case 5:return cellar||Knows("floor")?lines[5]:null;}
   return null;}
  bool Blocked=>!string.IsNullOrEmpty(d.Notice)||d.Busy||d.PaperOpen||d.Horror.Active||(d.Timecard&&d.Timecard.Blocking);
  IEnumerator SayWhenClear(string line,float after){float t=0;while(t<after){t+=Time.deltaTime;yield return null;}
   float w=0;while(w<30f&&Blocked){w+=Time.deltaTime;yield return null;}
   if(!Blocked&&d.Phase==ServicePhase.Playing&&!d.Horror.Caught)d.Say(line);} // never said under the clipboard or a card

  // ---- June's music box: a faint, tinny waltz where she is, that fades out
  AudioSource box;Coroutine fading;
  public void MusicBox(Vector3 at,float seconds,float volume,string pool="musicbox"){var clip=d.Audio?d.Audio.Pool(pool):null;if(!clip)return;MusicBoxes++;
   if(!box){box=new GameObject("V29 music box").AddComponent<AudioSource>();box.transform.SetParent(transform,false);box.playOnAwake=false;box.spatialBlend=1;box.rolloffMode=AudioRolloffMode.Custom;box.minDistance=1.5f;box.maxDistance=26f;box.SetCustomCurve(AudioSourceCurveType.CustomRolloff,new AnimationCurve(new Keyframe(0,1),new Keyframe(.058f,1),new Keyframe(.115f,.5f),new Keyframe(.23f,.25f),new Keyframe(.46f,.12f),new Keyframe(1,0))); /* V30: silent past 26 m */box.dopplerLevel=0;}
   if(fading!=null)StopCoroutine(fading);box.transform.position=at;box.clip=clip;box.time=Random.Range(0f,Mathf.Max(0f,clip.length-seconds-1f));box.pitch=.97f;box.volume=volume;box.Play();fading=StartCoroutine(Fade(seconds,volume));}
  public bool MusicBoxPlaying=>box&&box.isPlaying;
  IEnumerator Fade(float seconds,float volume){float t=0;while(t<seconds){t+=Time.deltaTime;if(box)box.volume=volume*Mathf.Clamp01((seconds-t)/1.5f);yield return null;}if(box)box.Stop();}
  public void StopMusicBox(){if(fading!=null)StopCoroutine(fading);fading=null;if(box)box.Stop();}
 }
}
