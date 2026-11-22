using UnityEngine;
namespace ServiceGameV2 {
 public sealed class ServiceInstrumentText:MonoBehaviour {
  public Material SurfaceMaterial;
  Material runtime;
  Font face;
  void Start(){
   var labels=GetComponentsInChildren<TextMesh>();
   if(!SurfaceMaterial||labels.Length==0)return;
   face=labels[0].font;runtime=new Material(SurfaceMaterial);
   foreach(var label in labels)label.GetComponent<Renderer>().sharedMaterial=runtime;
   Font.textureRebuilt+=Rebuilt;Rebuilt(face);
  }
  // V30: world lettering in a baked (not dynamic) font ignores a size or style override, and Unity logged a warning each
  // time one was redrawn (~400 a run); the ignored override is cleared - the same look, a quiet log
  public static int Quieted {get;private set;}
  public static void QuietFixedFonts(){foreach(var tm in FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(tm&&tm.font&&!tm.font.dynamic&&(tm.fontSize!=0||tm.fontStyle!=FontStyle.Normal)){tm.fontSize=0;tm.fontStyle=FontStyle.Normal;Quieted++;}}
  void Rebuilt(Font font){if(runtime&&font==face)runtime.mainTexture=font.material.mainTexture;}
  void OnDestroy(){Font.textureRebuilt-=Rebuilt;if(runtime)Destroy(runtime);}
 }
}
