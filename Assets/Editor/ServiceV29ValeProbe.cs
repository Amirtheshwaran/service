using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
namespace ServiceGameV2.Editor {
 public static partial class ServiceV19Rebuild {
  // V29: Vale's upstairs for the night-three chase - where the shut room is against the study and the way out
  public static void ValeProbe29(){Open();Physics.SyncTransforms();var nav=NavMesh.AddNavMeshData(county.Navigation);var sb=new StringBuilder();
   try{var p=county.Properties.First(x=>x.Index==1);var oc=p.OpeningCentre;var outside=oc-p.Inward*1.8f;
    float Len(Vector3 a,Vector3 b,out int corners){corners=0;var path=new NavMeshPath();if(!NavMesh.SamplePosition(a,out var ha,1.6f,NavMesh.AllAreas)||!NavMesh.SamplePosition(b,out var hb,1.6f,NavMesh.AllAreas))return -1;if(!NavMesh.CalculatePath(ha.position,hb.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)return -2;float l=0;for(int i=1;i<path.corners.Length;i++)l+=Vector3.Distance(path.corners[i-1],path.corners[i]);corners=path.corners.Length;return l;}
    sb.AppendLine($"door {p.Door.position:F2} opening {oc:F2} inward {p.Inward:F2} table {p.TableApproach.position:F2} delivery {(p.DeliveryPoint?p.DeliveryPoint.position:Vector3.zero):F2} spawn {p.EntitySpawn.position:F2} gate {p.Gate.position:F2}");
    sb.AppendLine($"table->outside {Len(p.TableApproach.position,outside,out var c0):F1} m ({c0} corners); spawn->table {Len(p.EntitySpawn.position,p.TableApproach.position,out _):F1}; spawn->outside {Len(p.EntitySpawn.position,outside,out _):F1}; outside->gate {Len(outside,p.Gate.position,out _):F1}");
    foreach(var t in PropRoots(p).Where(t=>IdOf(t).StartsWith("shut-")||IdOf(t).StartsWith("study-")||IdOf(t).StartsWith("uphall")||IdOf(t).StartsWith("landing")))sb.AppendLine($"  {IdOf(t)} {t.position:F2}");
    // candidate spawns: a grid upstairs (floor about 4.4) - path to the table and to the way out
    for(float x=95f;x<=104.5f;x+=1f)for(float z=222f;z<=245f;z+=1f){var q=new Vector3(x,4.6f,z);if(!NavMesh.SamplePosition(q,out var h,.5f,NavMesh.AllAreas)||h.position.y<3.5f)continue;
     float toTable=Len(h.position,p.TableApproach.position,out _),toOut=Len(h.position,outside,out _);if(toTable<0||toOut<0)continue;
     sb.AppendLine($"upstairs {h.position:F1}: to table {toTable:F1}, to outside {toOut:F1}");}}
   finally{nav.Remove();}
   Directory.CreateDirectory(Path.Combine(Work,"Audit","v29"));File.WriteAllText(Path.Combine(Work,"Audit","v29","valeprobe29.txt"),sb.ToString());log.Append(sb.ToString());}
 }
}
