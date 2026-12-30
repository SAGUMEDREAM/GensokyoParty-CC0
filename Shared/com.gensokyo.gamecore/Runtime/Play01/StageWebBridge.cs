// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GP.Play01
{
    public sealed partial class StageWebClient
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string StageWebGetToken();
        [DllImport("__Internal")] static extern void StageWebSaveToken(string value);
        [DllImport("__Internal")] static extern float StageWebPixelRatio();
        [DllImport("__Internal")] static extern float StageWebSafeTop();
        [DllImport("__Internal")] static extern float StageWebSafeBottom();
        [DllImport("__Internal")] static extern void StageWebReady();
#if GP_STAGE_WEB_PROOF
        [DllImport("__Internal")] static extern void StageWebProof(string value);
#endif
        static string BridgeToken()=>StageWebGetToken();
        static void BridgeSaveToken(string value)=>StageWebSaveToken(value);
        static float BridgePixelRatio()=>StageWebPixelRatio();
        static float BridgeSafeTop()=>StageWebSafeTop();
        static float BridgeSafeBottom()=>StageWebSafeBottom();
        static void BridgeReady()=>StageWebReady();
#else
        static string BridgeToken()=>"";
        static void BridgeSaveToken(string value){}
        static float BridgePixelRatio()=>1;
        static float BridgeSafeTop()=>0;
        static float BridgeSafeBottom()=>0;
        static void BridgeReady(){}
#endif
        void UpdateProof()
        {
#if UNITY_WEBGL && !UNITY_EDITOR && GP_STAGE_WEB_PROOF
            proofFrames.Add(Time.unscaledDeltaTime);if(proofFrames.Count>300)proofFrames.RemoveAt(0);
            if(Time.unscaledTime<proofAt||State==null)return;proofAt=Time.unscaledTime+.16f;
            var pawns=world.GetComponentsInChildren<SpriteRenderer>().Where(s=>s.name.StartsWith("Quick pawn ",StringComparison.Ordinal)).OrderBy(s=>s.name).ToArray();
            var value=new WebProof{frame=Time.frameCount,width=Screen.width,height=Screen.height,seat=State.seat,active=State.active,phase=State.phase,version=State.version,
                busy=State.busy,animating=animation!=null,seconds=SecondsLeft(),resources=snapshot.resources,
                rehearsal=snapshot.scenario=="rehearsal",frameP50Ms=proofFrames.OrderBy(t=>t).ElementAt(proofFrames.Count/2)*1000,frameP95Ms=proofFrames.OrderBy(t=>t).ElementAt((int)(proofFrames.Count*.95f))*1000,
                camera=world.ViewCamera.pixelRect,receiptVisible=receipt&&receipt.gameObject.activeSelf,receiptInHeader=wide&&receiptText.Length>0&&Time.unscaledTime<receiptUntil,
                overflow=root.GetComponentsInChildren<TMPro.TMP_Text>().Where(t=>t.isTextOverflowing).Select(t=>t.text).ToArray(),
                pawnWorld=pawns.Select(p=>p.bounds.center).ToArray(),pawnPixels=pawns.Select(p=>world.ViewCamera.WorldToScreenPoint(p.bounds.center)).ToArray(),
                nodes=State.seats.Select(s=>s.node).ToArray(),cash=State.seats.Select(s=>s.cash).ToArray(),buttons=root.GetComponentsInChildren<Button>().Select(b=>{
                    var corners=new Vector3[4];((RectTransform)b.transform).GetWorldCorners(corners);
                    bool visible=b.GetComponentsInParent<RectMask2D>().All(m=>RectTransformUtility.RectangleContainsScreenPoint(m.rectTransform,(corners[0]+corners[2])*.5f));
                    return new WebProofButton{name=b.name,enabled=b.interactable,visible=visible,x=corners[0].x,y=Screen.height-corners[1].y,w=corners[2].x-corners[0].x,h=corners[1].y-corners[0].y};
                }).ToArray()};StageWebProof(JsonUtility.ToJson(value));
#endif
        }
#if GP_STAGE_WEB_PROOF
        float proofAt;
        readonly List<float> proofFrames=new List<float>();
        [Serializable] sealed class WebProof{public int frame,width,height,seat,active;public long version;public string phase,resources;public bool busy,animating,rehearsal,receiptVisible,receiptInHeader;public Rect camera;public float seconds,frameP50Ms,frameP95Ms;public string[] overflow;public int[] nodes,cash;public Vector3[] pawnWorld,pawnPixels;public WebProofButton[] buttons;}
        [Serializable] sealed class WebProofButton{public string name;public bool enabled,visible;public float x,y,w,h;}
#endif
    }
    sealed class StagePortraitFade : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper helper)
        {
            if(!IsActive())return;var rect=((RectTransform)transform).rect;var vertex=new UIVertex();
            for(int i=0;i<helper.currentVertCount;i++){helper.PopulateUIVertex(ref vertex,i);var color=vertex.color;color.a=(byte)(color.a*Mathf.Clamp01((vertex.position.y-rect.yMin)/(rect.height*.65f)));vertex.color=color;helper.SetUIVertex(vertex,i);}
        }
    }
    sealed class StageMapGesture : MonoBehaviour,IBeginDragHandler,IDragHandler,IPointerDownHandler,IPointerUpHandler
    {
        public QuickWorld World;
        readonly Dictionary<int,Vector2> fingers=new Dictionary<int,Vector2>();
        float pinch;
        public void OnPointerDown(PointerEventData e){fingers[e.pointerId]=e.position;if(fingers.Count==2)pinch=Vector2.Distance(fingers.Values.First(),fingers.Values.Last());}
        public void OnPointerUp(PointerEventData e){fingers.Remove(e.pointerId);pinch=0;}
        public void OnBeginDrag(PointerEventData e){}
        public void OnDrag(PointerEventData e){
            if(!World)return;fingers[e.pointerId]=e.position;
            if(fingers.Count==2){float distance=Vector2.Distance(fingers.Values.First(),fingers.Values.Last());World.PanPortrait(Vector2.zero,(pinch-distance)*.025f);pinch=distance;}
            else World.PanPortrait(e.delta,0);
        }
    }
}
