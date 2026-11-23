using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace ServiceGameV2.Editor {
 // V30 round 32: the terrain's "V17 Dead pine" tree prototype has no renderer on its prefab root, so Unity cannot draw it
 // ("The tree V17 Dead pine couldn't be instanced because the prefab contains no valid mesh renderer" at every load) and
 // its instances were never visible. The prototype and its invisible instances are removed; nothing on screen changes.
 public static partial class ServiceV19Rebuild {
  public static void FixDeadPine(){
   var scene=EditorSceneManager.OpenScene("Assets/Scenes/HollisCounty.unity");
   foreach(var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
    var td=t.terrainData;if(!td)continue;var protos=td.treePrototypes.ToList();
    int idx=protos.FindIndex(p=>p.prefab&&!p.prefab.GetComponent<MeshRenderer>()&&!p.prefab.GetComponent<LODGroup>());
    if(idx<0){Debug.Log("SERVICE fix: no undrawable tree prototype on "+t.name);continue;}
    string name=protos[idx].prefab.name;int before=td.treeInstanceCount;
    var keep=td.treeInstances.Where(i=>i.prototypeIndex!=idx).Select(i=>{if(i.prototypeIndex>idx)i.prototypeIndex--;return i;}).ToArray();
    td.treeInstances=new TreeInstance[0];protos.RemoveAt(idx);td.treePrototypes=protos.ToArray();td.treeInstances=keep;td.RefreshPrototypes();
    EditorUtility.SetDirty(td);EditorUtility.SetDirty(t);
    Debug.Log($"SERVICE fix: removed tree prototype {idx} '{name}' from {t.name}: {before} -> {td.treeInstanceCount} trees");
   }
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
 }
}
