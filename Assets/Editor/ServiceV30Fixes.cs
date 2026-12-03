using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace ServiceGameV2.Editor {
 // V30 round 32: the terrain's "V17 Dead pine" tree prototype has no renderer on its prefab root, so Unity cannot draw it
 // ("The tree V17 Dead pine couldn't be instanced because the prefab contains no valid mesh renderer" at every load) and
 // its instances were never visible. The prototype and its invisible instances are removed; nothing on screen changes.
 public static partial class ServiceV19Rebuild {
  // V30 round 33 (playtest: "carpet is glitchy there" - Route 9, night three): rugs lying in the floor's plane flickered
  // against it; every rug and carpet is raised 6 mm
  public static void LiftRugs(){
   var scene=EditorSceneManager.OpenScene("Assets/Scenes/HollisCounty.unity");int n=0;
   foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){var nm=r.name.ToLowerInvariant();if(!(nm.Contains("rug")||nm.Contains("carpet"))||nm.Contains("drug"))continue;
    Undo.RecordObject(r.transform,"lift");r.transform.position+=Vector3.up*.006f;EditorUtility.SetDirty(r.transform);n++;}
   Debug.Log("SERVICE fix: lifted "+n+" rugs/carpets by 6 mm");
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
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
  /* V30 round 34 (playtest: "some glitchy models, like night 3, at sofia or june"): READ-ONLY audit of glitch-prone
     renderers around County Route 9 (the last house and the roadside blink spot). Opens the scene, logs, never saves. */
  struct R9Tri{public int r,sub,ti;public Vector3 n,cen;public float d;public Vector2 a,b,c,mn,mx;}
  class R9Pair{public int ra,rb,sa,sb,cnt,frontB;public float area,dmax,gmin=1e9f,ex;public Vector3 pos,n;public Bounds bb;}
  class R9Pen{public float minH=1e9f,maxH=-1e9f;public int below,above,below1,above1;public Vector3 deep;}
  static string R9Path(Transform t){var s=t.name;while(t.parent){t=t.parent;s=t.name+"/"+s;}return s;}
  static string R9MatN(Renderer r){return string.Join(",",r.sharedMaterials.Select(z=>z?z.name:"NULL"));}
  static float R9Cr(Vector2 a,Vector2 b){return a.x*b.y-a.y*b.x;}
  static bool R9E(Vector3 p,Vector3 q,Vector3 n,Vector3 v){var e=q-p;return Vector3.Dot(Vector3.Cross(e,v-p),n)>=.01f*e.magnitude;}
  static bool R9In(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Vector3 v){return R9E(a,b,n,v)&&R9E(b,c,n,v)&&R9E(c,a,n,v);}
  static float R9D(Bounds b,float cx,float cz){float dx=Mathf.Max(0f,Mathf.Max(b.min.x-cx,cx-b.max.x)),dz=Mathf.Max(0f,Mathf.Max(b.min.z-cz,cz-b.max.z));return Mathf.Sqrt(dx*dx+dz*dz);}
  static bool R9InZone(Bounds b){return R9D(b,-20f,467f)<=45f||R9D(b,-3.5f,442.9f)<=12f;}
  static bool R9PtZone(Vector3 p){return new Vector2(p.x+20f,p.z-467f).magnitude<=46f||new Vector2(p.x+3.5f,p.z-442.9f).magnitude<=13f;}
  static Bounds R9WB(Bounds lb,Matrix4x4 m){var e=lb.extents;
   var w=new Vector3(Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z,Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z,Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z);
   return new Bounds(m.MultiplyPoint3x4(lb.center),w*2f);}
  static float R9Clip(Vector2[] A,Vector2[] B){
   var poly=new List<Vector2>(A);
   for(int e=0;e<3&&poly.Count>0;e++){var p0=B[e];var ed=B[(e+1)%3]-p0;var inp=poly;poly=new List<Vector2>(8);
    for(int i=0;i<inp.Count;i++){var c=inp[i];var pr=inp[(i+inp.Count-1)%inp.Count];float dc=R9Cr(ed,c-p0),dp=R9Cr(ed,pr-p0);
     if(dc>=0f){if(dp<0f)poly.Add(pr+(c-pr)*(dp/(dp-dc)));poly.Add(c);}else if(dp>=0f)poly.Add(pr+(c-pr)*(dp/(dp-dc)));}}
   float ar=0f;for(int i=0;i<poly.Count;i++){var p=poly[i];var q=poly[(i+1)%poly.Count];ar+=p.x*q.y-q.x*p.y;}return Mathf.Abs(ar)*.5f;}
  static bool R9SameTri(R9Tri u,R9Tri v){bool M(Vector2 p){return (p-v.a).sqrMagnitude<1e-8f||(p-v.b).sqrMagnitude<1e-8f||(p-v.c).sqrMagnitude<1e-8f;}return M(u.a)&&M(u.b)&&M(u.c);}
  static string R9Mat(Renderer r,Mesh m){
   var mats=r.sharedMaterials;var sb=new System.Text.StringBuilder();if(mats.Length==0)sb.Append("NO MATERIALS; ");
   for(int i=0;i<mats.Length;i++){var mt=mats[i];if(!mt){sb.Append("NULL MATERIAL slot "+i+"; ");continue;}var sh=mt.shader;
    if(!sh){sb.Append("NULL SHADER "+mt.name+"; ");continue;}var sn=sh.name;
    if(sn=="Hidden/InternalErrorShader"||ShaderUtil.ShaderHasError(sh))sb.Append("ERROR SHADER "+mt.name+" ("+sn+"); ");
    else if(sn=="Standard"||sn.StartsWith("Standard (")||sn.StartsWith("Legacy Shaders/")||sn.StartsWith("Autodesk")||sn.StartsWith("Mobile/")||sn.StartsWith("Nature/"))sb.Append("BUILT-IN SHADER (pink in URP) "+mt.name+" ("+sn+"); ");}
   if(m){if(mats.Length<m.subMeshCount)sb.Append("submeshes "+m.subMeshCount+" > materials "+mats.Length+"; ");
    else if(mats.Length>m.subMeshCount)sb.Append("materials "+mats.Length+" > submeshes "+m.subMeshCount+" (last submesh redrawn); ");}
   return sb.ToString();}
  public static void AuditRoute9Glitches(){
   EditorSceneManager.OpenScene("Assets/Scenes/HollisCounty.unity");var sw=System.Diagnostics.Stopwatch.StartNew();
   var IC=System.Text.RegularExpressions.RegexOptions.IgnoreCase;
   var veg=new System.Text.RegularExpressions.Regex("grass|fern|foliage|leaf|leaves|bush|shrub|ivy|weed|flower|hedge|tree|pine|branch|moss|bramble|reed",IC);
   var nat=new System.Text.RegularExpressions.Regex("rock|stone|boulder|log|stump|root|pebble|cliff|dirt|mud|gravel",IC);
   var kw=new System.Text.RegularExpressions.Regex("apparition|sofia|june|ghost|girl|mother|walter|figure|child",IC);
   var lodRx=new System.Text.RegularExpressions.Regex("lod ?_?[1-9]",IC);
   void L(string msg){Debug.Log("SERVICE audit: "+msg);}
   string Tg(Renderer rr){return rr.gameObject.activeInHierarchy?"":" [inactive]";}
   /* LOD groups: renderers drawn only at LOD1+ stay out of the overlap tests */
   var lodHi=new HashSet<Renderer>();var inLod=new HashSet<Renderer>();var groups=Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include,FindObjectsSortMode.None);
   foreach(var g in groups){var lods=g.GetLODs();var l0=new HashSet<Renderer>();if(lods.Length>0)foreach(var q in lods[0].renderers)if(q)l0.Add(q);
    for(int i=0;i<lods.Length;i++)foreach(var q in lods[i].renderers)if(q){inLod.Add(q);if(i>0&&!l0.Contains(q))lodHi.Add(q);}}
   foreach(var g in groups){if(!R9PtZone(g.transform.position))continue;var lods=g.GetLODs();int nul=0;foreach(var ld in lods)foreach(var q in ld.renderers)if(!q)nul++;
    if(lods.Length==0)L("LODGROUP EMPTY "+R9Path(g.transform));if(nul>0)L("LODGROUP NULL RENDERERS x"+nul+" "+R9Path(g.transform));
    if(!g.enabled&&lods.Length>1)L("LODGROUP DISABLED (every LOD draws at once) "+R9Path(g.transform));}
   /* renderers in the two zones */
   var R=new List<Renderer>();var Ms=new List<Mesh>();var WB=new List<Bounds>();int noMesh=0;
   foreach(var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
    if(!r.enabled||r.forceRenderingOff)continue;Mesh m;Bounds b;
    if(r is MeshRenderer){var mf=r.GetComponent<MeshFilter>();m=mf?mf.sharedMesh:null;if(!m){noMesh++;continue;}b=R9WB(m.bounds,r.transform.localToWorldMatrix);}
    else if(r is SkinnedMeshRenderer){var sk=(SkinnedMeshRenderer)r;m=sk.sharedMesh;b=R9WB(sk.localBounds,(sk.rootBone?sk.rootBone:sk.transform).localToWorldMatrix);}
    else continue;
    if(!R9InZone(b))continue;R.Add(r);Ms.Add(m);WB.Add(b);}
   L("zone renderers "+R.Count+" (meshless skipped scene-wide "+noMesh+")");
   var tris=new List<R9Tri>(1<<18);var basis=new Dictionary<long,Vector3[]>();var buckets=new Dictionary<long,List<int>>();
   var bigR=new List<int>();var bigV=new List<Vector3>();
   var verts=new Vector3[R.Count][];var nrm=new Vector3[R.Count][];var thin=new float[R.Count];int nMat=0,nMir=0;
   for(int i=0;i<R.Count;i++){var r=R[i];var m=Ms[i];var t=r.transform;var ls=t.lossyScale;
    var mi=R9Mat(r,m);if(mi.Length>0&&++nMat<=40)L("MATERIAL "+R9Path(t)+Tg(r)+" mesh="+(m?m.name:"null")+" :: "+mi+" mats="+R9MatN(r));
    if(ls.x*ls.y*ls.z<0f&&++nMir<=25)L("MIRRORED "+R9Path(t)+Tg(r)+" lossyScale="+ls.ToString("F2"));
    if(Mathf.Min(Mathf.Abs(ls.x),Mathf.Min(Mathf.Abs(ls.y),Mathf.Abs(ls.z)))<1e-3f)L("ZERO SCALE "+R9Path(t)+Tg(r)+" "+ls.ToString("F4"));
    if(!inLod.Contains(r)&&lodRx.IsMatch(r.name))L("LOD MESH OUTSIDE ANY LODGROUP (always drawn) "+R9Path(t)+Tg(r));
    if(r is SkinnedMeshRenderer||!m||lodHi.Contains(r)||r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)continue;
    if(veg.IsMatch(r.name)||veg.IsMatch(m.name))continue;
    Vector3[] mv;try{mv=m.vertices;}catch(System.Exception ex){L("UNREADABLE "+m.name+" "+ex.Message);continue;}
    var l2w=t.localToWorldMatrix;var wv=new Vector3[mv.Length];for(int k=0;k<mv.Length;k++)wv[k]=l2w.MultiplyPoint3x4(mv[k]);verts[i]=wv;
    var sz=Vector3.Scale(m.bounds.size,new Vector3(Mathf.Abs(ls.x),Mathf.Abs(ls.y),Mathf.Abs(ls.z)));thin[i]=Mathf.Min(sz.x,Mathf.Min(sz.y,sz.z));
    if(thin[i]<.02f){var mn0=m.normals;if(mn0.Length==mv.Length){var wn=new Vector3[mn0.Length];for(int k=0;k<mn0.Length;k++)wn[k]=l2w.MultiplyVector(mn0[k]).normalized;nrm[i]=wn;}}
    var mats=r.sharedMaterials;
    for(int s=0;s<m.subMeshCount;s++){if(m.GetTopology(s)!=MeshTopology.Triangles)continue;var ix=m.GetTriangles(s);var mt=mats.Length>0?mats[Mathf.Min(s,mats.Length-1)]:null;
     bool two=mt&&mt.HasProperty("_Cull")&&mt.GetFloat("_Cull")<.5f;
     for(int k=0;k+2<ix.Length;k+=3){var p0=wv[ix[k]];var p1=wv[ix[k+1]];var p2=wv[ix[k+2]];var cr=Vector3.Cross(p1-p0,p2-p0);float ar=cr.magnitude*.5f;if(ar<1e-4f)continue;
      var cen=(p0+p1+p2)/3f;if(!R9PtZone(cen))continue;var n=cr/(2f*ar);
      if(ar>=.04f){bigR.Add(i);bigV.Add(p0);bigV.Add(p1);bigV.Add(p2);bigV.Add(n);}
      for(int f=0;f<(two?2:1);f++){var nn=f==0?n:-n;int qx=Mathf.RoundToInt(nn.x*40f),qy=Mathf.RoundToInt(nn.y*40f),qz=Mathf.RoundToInt(nn.z*40f);long key=(long)(qx+64)|((long)(qy+64)<<8)|((long)(qz+64)<<16);
       if(!basis.TryGetValue(key,out var bs)){var N=new Vector3(qx,qy,qz).normalized;var u=Vector3.Cross(N,Mathf.Abs(N.y)<.9f?Vector3.up:Vector3.right).normalized;bs=new[]{u,Vector3.Cross(N,u)};basis[key]=bs;buckets[key]=new List<int>();}
       var A=new Vector2(Vector3.Dot(p0,bs[0]),Vector3.Dot(p0,bs[1]));var B=new Vector2(Vector3.Dot(p1,bs[0]),Vector3.Dot(p1,bs[1]));var C=new Vector2(Vector3.Dot(p2,bs[0]),Vector3.Dot(p2,bs[1]));
       if(R9Cr(B-A,C-A)<0f){var tmp=B;B=C;C=tmp;}
       buckets[key].Add(tris.Count);tris.Add(new R9Tri{r=i,sub=s,ti=k,n=nn,cen=cen,d=Vector3.Dot(nn,cen),a=A,b=B,c=C,mn=Vector2.Min(A,Vector2.Min(B,C)),mx=Vector2.Max(A,Vector2.Max(B,C))});}}}}
   L("triangles "+tris.Count+" buckets "+buckets.Count+" big "+bigR.Count+" t="+sw.ElapsedMilliseconds+"ms");
   /* 1: coplanar overlapping faces (same facing, planes within TOL) between renderers, or inside one renderer */
   var exL=new List<(R9Tri a,R9Tri b,float ov)>();const float TOL=.004f;var pairs=new Dictionary<long,R9Pair>();var ta=new Vector2[3];var tb=new Vector2[3];
   foreach(var lst in buckets.Values){if(lst.Count<2)continue;lst.Sort((p,q)=>tris[p].d.CompareTo(tris[q].d));int s0=0;
    while(s0<lst.Count){int e0=s0+1;while(e0<lst.Count&&tris[lst[e0]].d-tris[lst[e0-1]].d<=TOL)e0++;
     if(e0-s0>1){var cl=lst.GetRange(s0,e0-s0);cl.Sort((p,q)=>tris[p].mn.x.CompareTo(tris[q].mn.x));var active=new List<int>();
      foreach(var qi in cl){var Ti=tris[qi];for(int k=active.Count-1;k>=0;k--)if(tris[active[k]].mx.x<Ti.mn.x){active[k]=active[active.Count-1];active.RemoveAt(active.Count-1);}
       foreach(var qj in active){var Tj=tris[qj];if(Mathf.Abs(Tj.d-Ti.d)>TOL||Tj.mx.y<Ti.mn.y||Tj.mn.y>Ti.mx.y||Vector3.Dot(Ti.n,Tj.n)<.9999f)continue;
        if(Tj.r==Ti.r&&R9SameTri(Ti,Tj))continue;
        ta[0]=Ti.a;ta[1]=Ti.b;ta[2]=Ti.c;tb[0]=Tj.a;tb[1]=Tj.b;tb[2]=Tj.c;float ov=R9Clip(ta,tb);if(ov<1e-5f)continue;
        int ra=Mathf.Min(Ti.r,Tj.r),rb=Mathf.Max(Ti.r,Tj.r);long pk=((long)ra<<32)|(uint)rb;
        if(!pairs.TryGetValue(pk,out var P)){P=new R9Pair{ra=ra,rb=rb,sa=Ti.sub,sb=Tj.sub,pos=Ti.cen,n=Ti.n};pairs[pk]=P;}
        float gp=Mathf.Abs(Tj.d-Ti.d);if(P.cnt==0)P.bb=new Bounds(Ti.cen,Vector3.zero);P.bb.Encapsulate(Ti.cen);P.bb.Encapsulate(Tj.cen);P.gmin=Mathf.Min(P.gmin,gp);if(gp<=.0005f)P.ex+=ov;if(((Ti.r==P.rb)?Ti.d-Tj.d:Tj.d-Ti.d)>0f)P.frontB++;
        if(gp<=.0001f&&ov>=.0005f&&exL.Count<300)exL.Add((Ti,Tj,ov));P.area+=ov;P.cnt++;P.dmax=Mathf.Max(P.dmax,gp);}
       active.Add(qi);}}
     s0=e0;}}
   var pl=pairs.Values.Where(z=>z.area>=.0016f).OrderByDescending(z=>z.area).ToList();L("coplanar overlap pairs "+pairs.Count+", >=16cm2: "+pl.Count+" t="+sw.ElapsedMilliseconds+"ms");
   foreach(var p in pl.Take(70)){var A=R[p.ra];var B=R[p.rb];bool dup=p.ra!=p.rb&&Ms[p.ra]==Ms[p.rb]&&(A.transform.position-B.transform.position).magnitude<.01f;
    L("ZFIGHT "+(p.ra==p.rb?"SELF sub"+p.sa+"/"+p.sb+" ":"")+(dup?"DUPLICATE ":"")+(p.area*1e4f).ToString("F0")+"cm2 gap<="+(p.dmax*1000f).ToString("F1")+"mm n="+p.n.ToString("F1")+" gapMin="+(p.gmin*1000f).ToString("F2")+"mm exact="+(p.ex*1e4f).ToString("F0")+"cm2 Bfront="+p.frontB+"/"+p.cnt+" box="+p.bb.min.ToString("F2")+".."+p.bb.max.ToString("F2")+" | "+R9Path(A.transform)+Tg(A)+" {"+(Ms[p.ra]?Ms[p.ra].name:"")+"|"+R9MatN(A)+"}"+(p.ra==p.rb?"":" | "+R9Path(B.transform)+Tg(B)+" {"+(Ms[p.rb]?Ms[p.rb].name:"")+"|"+R9MatN(B)+"}"));}
   Vector2 UVc(R9Tri q){var um=Ms[q.r];var uv=um.uv;if(uv.Length==0)return Vector2.zero;var ix=um.GetTriangles(q.sub);return (uv[ix[q.ti]]+uv[ix[q.ti+1]]+uv[ix[q.ti+2]])/3f;}
   foreach(var eg in exL.GroupBy(z=>((long)z.a.r<<32)|(uint)z.b.r))foreach(var e in eg.OrderByDescending(z=>z.ov).Take(6))L("EXACT "+R[e.a.r].name+" tri"+e.a.ti/3+"(sub"+e.a.sub+") uv="+UVc(e.a).ToString("F3")+" vs "+R[e.b.r].name+" tri"+e.b.ti/3+"(sub"+e.b.sub+") uv="+UVc(e.b).ToString("F3")+" area="+(e.ov*1e4f).ToString("F0")+"cm2 at "+e.a.cen.ToString("F2")+" / "+e.b.cen.ToString("F2")+" n="+e.a.n.ToString("F2"));
   bool Blocked(Vector3 o,Vector3 e){var d=e-o;float len=d.magnitude;var sb2=new Bounds(o,Vector3.zero);sb2.Encapsulate(e);
    for(int i=0;i<R.Count;i++){if(verts[i]==null||!WB[i].Intersects(sb2))continue;var wv=verts[i];var ix=Ms[i].triangles;
     for(int k=0;k+2<ix.Length;k+=3){var a=wv[ix[k]];var e1=wv[ix[k+1]]-a;var e2=wv[ix[k+2]]-a;var pv=Vector3.Cross(d,e2);float det=Vector3.Dot(e1,pv);if(Mathf.Abs(det)<1e-9f)continue;float inv=1f/det;var tv=o-a;float u=Vector3.Dot(tv,pv)*inv;if(u<0f||u>1f)continue;
      var qv=Vector3.Cross(tv,e1);float v=Vector3.Dot(d,qv)*inv;if(v<0f||u+v>1f)continue;float tt=Vector3.Dot(e2,qv)*inv;if(tt>1e-4f&&tt<1f-.004f/len)return true;}}
    return false;}
   foreach(var eg in exL.GroupBy(z=>((long)z.a.r<<32)|(uint)z.b.r)){if(eg.Sum(z=>z.ov)<.01f)continue;var e0=eg.OrderByDescending(z=>z.ov).First();var c=(e0.a.cen+e0.b.cen)*.5f+e0.a.n*.002f;int vis=0,tot=0;var sbv=new System.Text.StringBuilder();
    for(int az=0;az<9;az++){var o=az<8?new Vector3(c.x+2.5f*Mathf.Cos(az*Mathf.PI/4f),1.65f,c.z+2.5f*Mathf.Sin(az*Mathf.PI/4f)):c+e0.a.n*1.2f;if(Vector3.Dot(o-c,e0.a.n)<=0f)continue;tot++;if(!Blocked(o,c)){vis++;sbv.Append(o.ToString("F1")+" ");}}
    L("VIS "+R9Path(R[e0.a.r].transform)+" exact overlap "+(eg.Sum(z=>z.ov)*1e4f).ToString("F0")+"cm2 at "+c.ToString("F2")+": seen from "+vis+"/"+tot+" eye points "+sbv);}
   /* 2: stacked copies of one mesh, and different meshes with near-identical bounds */
   var byMesh=new Dictionary<Mesh,List<int>>();for(int i=0;i<R.Count;i++)if(Ms[i]&&!(R[i] is SkinnedMeshRenderer)&&!lodHi.Contains(R[i])){if(!byMesh.TryGetValue(Ms[i],out var bl0))byMesh[Ms[i]]=bl0=new List<int>();bl0.Add(i);}
   int nDup=0;foreach(var bl in byMesh.Values)for(int x=0;x<bl.Count;x++)for(int y=x+1;y<bl.Count;y++){var t1=R[bl[x]].transform;var t2=R[bl[y]].transform;
    if((t1.position-t2.position).magnitude<.02f&&Quaternion.Angle(t1.rotation,t2.rotation)<2f&&(t1.lossyScale-t2.lossyScale).magnitude<.02f&&++nDup<=40)L("DUP COPY {"+Ms[bl[x]].name+"} at "+t1.position.ToString("F3")+" | "+R9Path(t1)+Tg(R[bl[x]])+" | "+R9Path(t2)+Tg(R[bl[y]]));}
   var idx=Enumerable.Range(0,R.Count).Where(z=>!lodHi.Contains(R[z])&&WB[z].size.magnitude>.15f).OrderBy(z=>WB[z].center.x).ToList();int nNb=0;
   for(int x=0;x<idx.Count;x++)for(int y=x+1;y<idx.Count&&WB[idx[y]].center.x-WB[idx[x]].center.x<.02f;y++){int i=idx[x],j=idx[y];if(Ms[i]==Ms[j])continue;
    if((WB[i].center-WB[j].center).magnitude<.02f&&(WB[i].size-WB[j].size).magnitude<.03f&&++nNb<=30)L("NEAR-IDENTICAL BOUNDS size="+WB[i].size.ToString("F2")+" at "+WB[i].center.ToString("F2")+" | "+R9Path(R[i].transform)+Tg(R[i])+" {"+(Ms[i]?Ms[i].name:"")+"} | "+R9Path(R[j].transform)+Tg(R[j])+" {"+(Ms[j]?Ms[j].name:"")+"}");}
   L("dup copies "+nDup+", near-identical bounds "+nNb);
   /* 3: props whose vertices sit both in front of and behind a big face of another renderer (sunk into / through it);
      thin props (rugs, papers, posters) count only their front-facing vertices, at 1 mm */
   var grid=new Dictionary<long,List<int>>();
   for(int t=0;t<bigR.Count;t++){var a=bigV[t*4];var b=bigV[t*4+1];var c=bigV[t*4+2];
    int x0=Mathf.Max(-67,Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x)))),x1=Mathf.Min(27,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
    int z0=Mathf.Max(420,Mathf.FloorToInt(Mathf.Min(a.z,Mathf.Min(b.z,c.z)))),z1=Mathf.Min(514,Mathf.FloorToInt(Mathf.Max(a.z,Mathf.Max(b.z,c.z))));
    for(int gx=x0;gx<=x1;gx++)for(int gz=z0;gz<=z1;gz++){long k=((long)gx<<32)|(uint)gz;if(!grid.TryGetValue(k,out var gl))grid[k]=gl=new List<int>();gl.Add(t);}}
   var pen=new Dictionary<long,R9Pen>();var rugRx=new System.Text.RegularExpressions.Regex("rug|carpet|doormat|runner|(^|[^a-z])mat([^a-z]|$)",IC);
   for(int i=0;i<R.Count;i++){var wv=verts[i];if(wv==null)continue;var sz=WB[i].size;if(((sz.x>2.5f?1:0)+(sz.y>2.5f?1:0)+(sz.z>2.5f?1:0)>=2&&!rugRx.IsMatch(R[i].name))||nat.IsMatch(R[i].name)||nat.IsMatch(Ms[i].name))continue;
    bool th=thin[i]<.02f;var wn=nrm[i];int step=Mathf.Max(1,wv.Length/20000);
    for(int k=0;k<wv.Length;k+=step){var v=wv[k];if(!grid.TryGetValue(((long)Mathf.FloorToInt(v.x)<<32)|(uint)Mathf.FloorToInt(v.z),out var gl))continue;
     foreach(var t in gl){int j=bigR[t];if(j==i)continue;var n=bigV[t*4+3];var a=bigV[t*4];float h=Vector3.Dot(n,v-a);if(h<-.3f||h>.3f)continue;
      if(th&&wn!=null&&Vector3.Dot(wn[k],n)<.7f)continue;if(!R9In(a,bigV[t*4+1],bigV[t*4+2],n,v))continue;
      long pk=((long)i<<32)|(uint)t;if(!pen.TryGetValue(pk,out var P)){P=new R9Pen();pen[pk]=P;}
      if(h<P.minH){P.minH=h;P.deep=v;}if(h>P.maxH)P.maxH=h;if(h<-.01f)P.below++;if(h>.01f)P.above++;if(h<-.001f)P.below1++;if(h>.001f)P.above1++;}}}
   var best=new Dictionary<long,KeyValuePair<float,string>>();var rugs=new Dictionary<int,Vector2>();
   foreach(var kv in pen){int i=(int)(kv.Key>>32),t=(int)(kv.Key&0xffffffffL),j=bigR[t];var P=kv.Value;bool th=thin[i]<.02f;var fn=bigV[t*4+3];
    if(fn.y>.9f&&rugRx.IsMatch(R[i].name)){var cur=rugs.TryGetValue(i,out var rv)?rv:new Vector2(1e9f,-1e9f);rugs[i]=new Vector2(Mathf.Min(cur.x,P.minH),Mathf.Max(cur.y,P.maxH));}
    if(th?!(P.below1>=1&&P.above1>=1):!(P.below>=3&&P.above>=3&&P.minH<-.015f))continue;
    var ga=PrefabUtility.GetNearestPrefabInstanceRoot(R[i].gameObject);if(ga&&ga==PrefabUtility.GetNearestPrefabInstanceRoot(R[j].gameObject))continue;
    float dep=-P.minH;long rk=((long)i<<32)|(uint)j;if(best.TryGetValue(rk,out var ob)&&ob.Key>=dep)continue;
    best[rk]=new KeyValuePair<float,string>(dep,(th?"THIN-CROSS ":"PENETRATES ")+(dep*1000f).ToString("F0")+"mm behind face n="+fn.ToString("F1")+" (front +"+(P.maxH*1000f).ToString("F0")+"mm; verts front "+P.above1+" behind "+P.below1+") at "+P.deep.ToString("F2")+" | "+R9Path(R[i].transform)+Tg(R[i])+" {"+(Ms[i]?Ms[i].name:"")+"} INTO "+R9Path(R[j].transform)+Tg(R[j])+" {"+(Ms[j]?Ms[j].name:"")+"}");}
   var bl2=best.Values.ToList();L("thin crossings "+bl2.Count(z=>z.Value.StartsWith("THIN"))+", penetrations "+bl2.Count(z=>z.Value.StartsWith("PEN"))+" t="+sw.ElapsedMilliseconds+"ms");
   foreach(var kv in bl2.Where(z=>z.Value.StartsWith("THIN")).OrderByDescending(z=>z.Key).Take(30))L(kv.Value);
   foreach(var kv in bl2.Where(z=>z.Value.StartsWith("PEN")).OrderByDescending(z=>z.Key).Take(45))L(kv.Value);
   foreach(var kv in rugs)L("RUG "+R9Path(R[kv.Key].transform)+Tg(R[kv.Key])+" {"+(Ms[kv.Key]?Ms[kv.Key].name:"")+"} top vs up-faces below: lowest "+(kv.Value.x*1000f).ToString("F1")+"mm highest "+(kv.Value.y*1000f).ToString("F1")+"mm"+(thin[kv.Key]<.02f?" (front verts)":" (all verts)"));
   /* 4: skinned characters in the zones, and anything named like the night-three figures anywhere */
   int nSk=0;foreach(var sk in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
    var path=R9Path(sk.transform);var sbn=R9WB(sk.localBounds,(sk.rootBone?sk.rootBone:sk.transform).localToWorldMatrix);if(!R9InZone(sbn)&&!kw.IsMatch(path))continue;
    var m=sk.sharedMesh;var bones=sk.bones;int nul=bones.Count(z=>!z),bp=m?m.bindposes.Length:0;var an=sk.GetComponentInParent<Animator>(true);
    string iss=(m?"":"NO MESH; ")+(nul>0?"NULL BONES "+nul+"; ":"")+(m&&bp!=bones.Length?"bindposes "+bp+"!=bones "+bones.Length+"; ":"")+(sk.rootBone?"":"no rootBone; ")
     +(m&&sk.localBounds.size.magnitude<.5f*m.bounds.size.magnitude?"localBounds small "+sk.localBounds.size.ToString("F2")+" vs mesh "+m.bounds.size.ToString("F2")+"; ":"")
     +(an?(an.runtimeAnimatorController?"":"animator without controller; ")+(an.avatar?(an.avatar.isValid?"":"avatar INVALID; "):"no avatar; "):"no animator; ")+R9Mat(sk,m);
    if(++nSk<=40)L("SKINNED "+path+(sk.gameObject.activeInHierarchy?"":" [inactive]")+(sk.enabled?"":" [disabled]")+" mesh="+(m?m.name:"null")+" verts="+(m?m.vertexCount:0)+" bones="+bones.Length+" center="+sbn.center.ToString("F1")+" offscreen="+sk.updateWhenOffscreen+" mats="+R9MatN(sk)+" :: "+iss);}
   int nKey=0;foreach(var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){var path=R9Path(mr.transform);if(!kw.IsMatch(path))continue;var mf=mr.GetComponent<MeshFilter>();var m=mf?mf.sharedMesh:null;
    if(++nKey<=40)L("KEYOBJ "+path+(mr.gameObject.activeInHierarchy?"":" [inactive]")+(mr.enabled?"":" [disabled]")+" mesh="+(m?m.name:"null")+" pos="+mr.transform.position.ToString("F1")+" lossy="+mr.transform.lossyScale.ToString("F2")+" mats="+R9MatN(mr)+" "+R9Mat(mr,m));}
   foreach(var sk in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){if(sk.bones.Length<40)continue;var an=sk.GetComponentInParent<Animator>(true);var ap=sk.sharedMesh?AssetDatabase.GetAssetPath(sk.sharedMesh):"";var mimp=AssetImporter.GetAtPath(ap) as ModelImporter;
    var ctl=an?an.runtimeAnimatorController:null;string clips=ctl?string.Join(",",ctl.animationClips.Select(z=>z.name+(z.isHumanMotion?"[human]":"[generic]")+(z.legacy?"[legacy]":""))):"-";
    L("CHAR "+R9Path(sk.transform)+(sk.gameObject.activeInHierarchy?"":" [inactive]")+" mesh="+(sk.sharedMesh?sk.sharedMesh.name:"null")+" import="+(mimp?mimp.animationType.ToString():"?")+" animator="+(an?an.name:"none")+" ctl="+(ctl?ctl.name:"none")+" avatar="+(an&&an.avatar?an.avatar.name+(an.avatar.isHuman?"(human)":"(generic)"):"none")+" clips="+clips+" cull="+(an?an.cullingMode.ToString():"")+" pos="+sk.transform.position.ToString("F1")+" mats="+R9MatN(sk));}
   /* 5: rug clearance per surface below (top-facing vertices vs all), the blink figure's rig, LOD pairs drawn together */
   foreach(var i in Enumerable.Range(0,R.Count).Where(z=>verts[z]!=null&&rugRx.IsMatch(R[z].name))){var wv=verts[i];var mnr=Ms[i].normals;var l2w=R[i].transform.localToWorldMatrix;var st=new Dictionary<int,Vector4>();
    for(int k=0;k<wv.Length;k++){var v=wv[k];bool top=mnr.Length==wv.Length&&l2w.MultiplyVector(mnr[k]).normalized.y>.7f;if(!grid.TryGetValue(((long)Mathf.FloorToInt(v.x)<<32)|(uint)Mathf.FloorToInt(v.z),out var gl))continue;
     foreach(var t in gl){int j=bigR[t];if(j==i)continue;var n=bigV[t*4+3];if(n.y<.9f)continue;var a=bigV[t*4];float h=Vector3.Dot(n,v-a);if(h<-.3f||h>.3f)continue;if(!R9In(a,bigV[t*4+1],bigV[t*4+2],n,v))continue;
      var s4=st.TryGetValue(j,out var o)?o:new Vector4(1e9f,-1e9f,1e9f,-1e9f);if(top){s4.x=Mathf.Min(s4.x,h);s4.y=Mathf.Max(s4.y,h);}s4.z=Mathf.Min(s4.z,h);s4.w=Mathf.Max(s4.w,h);st[j]=s4;}}
    foreach(var e in st)L("RUGFACE "+R[i].name+Tg(R[i])+" at "+WB[i].center.ToString("F2")+" size "+WB[i].size.ToString("F2")+" over "+R9Path(R[e.Key].transform)+" {"+(Ms[e.Key]?Ms[e.Key].name:"")+"}: top verts "+(e.Value.x*1000f).ToString("F1")+".."+(e.Value.y*1000f).ToString("F1")+"mm, all verts "+(e.Value.z*1000f).ToString("F1")+".."+(e.Value.w*1000f).ToString("F1")+"mm");}
   foreach(var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)){if(tr.name!="V25 apparition")continue;
    L("APP comps "+string.Join(",",tr.GetComponentsInChildren<Component>(true).Where(z=>z&&!(z is Transform)).Select(z=>z.GetType().Name+"@"+z.name).Distinct())+" activeSelf="+tr.gameObject.activeSelf+" pos="+tr.position.ToString("F2")+" scale="+tr.lossyScale.ToString("F2"));
    foreach(var la in tr.GetComponentsInChildren<Animation>(true))L("APP legacy Animation on "+la.name+" clip="+(la.clip?la.clip.name:"null")+" auto="+la.playAutomatically+" enabled="+la.enabled+" clips="+la.GetClipCount());
    var smr=tr.GetComponentInChildren<SkinnedMeshRenderer>(true);if(!smr)continue;var ap=AssetDatabase.GetAssetPath(smr.sharedMesh);
    L("APP fbx "+ap+" clips="+string.Join(",",AssetDatabase.LoadAllAssetsAtPath(ap).OfType<AnimationClip>().Where(z=>!z.name.StartsWith("__preview")).Select(z=>z.name+(z.legacy?"[legacy]":"")+"("+z.length.ToString("F1")+"s)")));
    foreach(var mt in smr.sharedMaterials)if(mt)L("APP mat "+mt.name+" shader="+mt.shader.name+" queue="+mt.renderQueue+" cull="+(mt.HasProperty("_Cull")?mt.GetFloat("_Cull").ToString():"-")+" surface="+(mt.HasProperty("_Surface")?mt.GetFloat("_Surface").ToString():"-"));
    foreach(var bn in smr.bones.Where(z=>z&&z.childCount>0)){var lnm=bn.name.ToLowerInvariant();if(!(lnm.Contains("upperarm")||(lnm.Contains("arm")&&!lnm.Contains("fore")&&!lnm.Contains("lower")&&!lnm.Contains("twist")&&!lnm.Contains("hand"))))continue;
     var ch=bn.GetChild(0);L("APP pose "+bn.name+" -> "+ch.name+" angle from hanging-down="+Vector3.Angle(ch.position-bn.position,-tr.up).ToString("F0")+"deg");}}
   foreach(var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)){if(!tr.name.ToLowerInvariant().EndsWith("_lod1")||!tr.parent)continue;var b0=tr.parent.Find(tr.name.Substring(0,tr.name.Length-5));
    if(b0&&b0.gameObject.activeSelf&&tr.gameObject.activeSelf)L("LODPAIR both active under "+R9Path(tr.parent)+(tr.gameObject.activeInHierarchy?"":" [inactive parent]")+" lodgroup="+(tr.parent.GetComponentInParent<LODGroup>(true)?"yes":"NO")+" ("+b0.name+" + "+tr.name+")");}
   L("done: skinned "+nSk+", keyobj "+nKey+", "+sw.ElapsedMilliseconds+"ms");
  }
  // V30 round 37c (zoom review): two tall grass clumps stood between the car stopped dead on Route 9 and Sofia on the
  // shoulder and hid her legs for the whole zoomed look. Tall verge grass within 2.6 m of her spot, on the road side of it,
  // is removed (grass behind her stays).
  public static void ClearSofiaVerge(){
   var scene=EditorSceneManager.OpenScene("Assets/Scenes/HollisCounty.unity");var cs=Object.FindFirstObjectByType<ServiceGameV2.CountyScene>(FindObjectsInactive.Include);
   var a=cs.LateRoute[4].position;var b=cs.LateRoute[5].position;var f=b-a;f.y=0;f.Normalize();var side=Vector3.Cross(Vector3.up,f);var spot=a+side*3.6f;int n=0;var names=new List<string>();
   foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).ToList()){if(!t||!t.name.StartsWith("Grass_Tall"))continue;var o=t.position-spot;o.y=0;if(o.magnitude>2.6f||Vector3.Dot(o,side)>.6f)continue;names.Add(t.name+" "+t.position.ToString("F2"));Undo.DestroyObjectImmediate(t.gameObject);n++;}
   Debug.Log("SERVICE fix: Sofia verge - removed "+n+" tall grass clumps: "+string.Join(", ",names)+" (her spot "+spot.ToString("F2")+")");
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
 }
}
