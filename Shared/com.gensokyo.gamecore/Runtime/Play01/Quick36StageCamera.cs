// SPDX-License-Identifier: CC0-1.0
using UnityEngine;
using UnityEngine.Rendering;

namespace GensokyoParty.Quick36
{
    public sealed partial class Quick36Game
    {
        Camera phoneCamera;
        RenderTexture phoneTarget;
        Texture2D phonePixels;
        byte[] phoneFrame;
        float phoneFrameAt;
        // A small public camera feed while WebGL is deferred; no canvas or private hands are rendered.
        byte[] StageBoardFrame()
        {
            if(phoneFrame!=null&&Time.unscaledTime-phoneFrameAt<.4f)return phoneFrame;
            if(!phoneCamera){
                phoneCamera=new GameObject("Public phone camera").AddComponent<Camera>();phoneCamera.transform.SetParent(transform,false);phoneCamera.enabled=false;
                phoneTarget=new RenderTexture(768,576,24,RenderTextureFormat.ARGB32);phoneTarget.Create();
                phonePixels=new Texture2D(768,576,TextureFormat.RGB24,false);
            }
            phoneCamera.CopyFrom(world.ViewCamera);phoneCamera.enabled=false;
            phoneCamera.rect=new Rect(0,0,1,1);
            phoneCamera.transform.SetPositionAndRotation(world.ViewCamera.transform.position,world.ViewCamera.transform.rotation);
            phoneCamera.aspect=768f/576f;
            phoneCamera.orthographicSize*=Mathf.Max(1,world.ViewCamera.aspect/phoneCamera.aspect);
            var request=new RenderPipeline.StandardRequest{destination=phoneTarget};
            RenderPipeline.SubmitRenderRequest(phoneCamera,request);
            var previous=RenderTexture.active;
            try{RenderTexture.active=phoneTarget;phonePixels.ReadPixels(new Rect(0,0,768,576),0,0);phonePixels.Apply(false);phoneFrame=phonePixels.EncodeToJPG(80);phoneFrameAt=Time.unscaledTime;return phoneFrame;}
            finally{RenderTexture.active=previous;}
        }
        void DisposeStageCamera(){if(phoneTarget){phoneTarget.Release();Destroy(phoneTarget);}if(phonePixels)Destroy(phonePixels);}
    }
}
