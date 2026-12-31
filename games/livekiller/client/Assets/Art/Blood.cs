using UnityEngine;
using System.Collections.Generic;

// Blood of a fly: drops thrown out of the wound and a short mist. One reusable dynamic mesh, nothing is allocated in a match.
public sealed class Blood : MonoBehaviour
{
    static readonly Queue<Blood> free=new Queue<Blood>();
    const int Drops=44, Mist=6, Count=Drops+Mist;
    const float Life=.8f, Delay=.035f;      // the tracer reaches the target first
    readonly Vector3[] vertices=new Vector3[4*Count], speed=new Vector3[Count];
    readonly Color32[] colors=new Color32[4*Count];
    readonly float[] size=new float[Count];
    static uint seed=1;
    Mesh mesh;
    Vector3 origin, look;
    float age, strength;
    int drops, mist;

    static float Next() { seed=seed*1664525u+1013904223u; return (seed>>8)/16777216f; }

    internal static Blood Take()
    {
        while(free.Count>0)
        {
            var b=free.Dequeue();
            if(b) return b;
        }
        return new GameObject("Blood").AddComponent<Blood>();
    }
    void Awake()
    {
        mesh=new Mesh { name="Blood" };
        mesh.MarkDynamic();
        var indices=new int[6*Count];
        var uv=new Vector2[vertices.Length];
        for(int k=0;k<Count;k++)
        {
            int i=k*4, j=k*6;
            indices[j]=i; indices[j+1]=i+1; indices[j+2]=i+2;
            indices[j+3]=i; indices[j+4]=i+2; indices[j+5]=i+3;
            uv[i]=new Vector2(-1,-1); uv[i+1]=new Vector2(1,-1); uv[i+2]=new Vector2(1,1); uv[i+3]=new Vector2(-1,1);
        }
        mesh.vertices=vertices;
        mesh.uv=uv;
        mesh.triangles=indices;
        gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=gameObject.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
    }
    internal void Launch(Vector3 at,Vector3 view,float scale,bool kill,float intensity,Material mat,bool sick=false)
    {
        origin=at-view*.22f*scale;
        look=view;
        age=0;
        strength=Mathf.Clamp01(intensity);
        drops=Mathf.RoundToInt((kill?Drops:20)*Mathf.Lerp(.4f,1,strength));
        mist=kill?Mist:3;
        Vector3 side=Vector3.Cross(Vector3.up,view).normalized;
        if(side.sqrMagnitude<.01f) side=Vector3.right;
        Vector3 up=Vector3.Cross(view,side);
        for(int k=0;k<Count;k++)
        {
            float a=Next()*2*Mathf.PI, fast=Next();
            bool drop=k<Drops;
            float push=(drop?.5f+2.9f*fast*fast:.25f)*(kill?1.25f:.85f)*scale;
            speed[k]=(side*Mathf.Cos(a)+up*(Mathf.Sin(a)+.25f)-view*(Next()*.8f))*push;
            size[k]=(drop?.012f+.034f*(1-fast)*Next():.13f+.07f*Next())*(kill?1.25f:1)*scale;
            byte red=(byte)(drop?118+52*Next():128);
            var tint=new Color32(red,(byte)(4+8*Next()),(byte)(8+6*Next()),0);
            if(sick) tint=new Color32((byte)(red*.52f),(byte)(red*.86f),(byte)(10+8*Next()),0);      // the infected creatures: a dark green fluid
            for(int i=k*4;i<k*4+4;i++) colors[i]=tint;
        }
        GetComponent<MeshRenderer>().sharedMaterial=mat;
        gameObject.SetActive(true);
        Draw();
    }
    void Draw()
    {
        float t=Mathf.Max(0,age-Delay);
        for(int k=0;k<Count;k++)
        {
            bool drop=k<Drops, on=age>=Delay&&(drop?k<drops:k-Drops<mist);
            float drag=(1-Mathf.Exp(-2.2f*t))/2.2f;
            var p=origin+speed[k]*drag+Vector3.down*(drop?3.4f*t*t:.25f*t*t);
            var v=speed[k]*Mathf.Exp(-2.2f*t)+Vector3.down*(drop?6.8f*t:0);
            // Drops stretch along their flight, the mist spreads and fades.
            var along=v-look*Vector3.Dot(v,look);
            float pace=along.magnitude;
            along=pace>.01f?along/pace:Vector3.up;
            var across=Vector3.Cross(look,along);
            float w=size[k]*(drop?1-.45f*t/Life:1+5*t), l=drop?w*(1+Mathf.Min(2.6f,pace*.9f)):w;
            float alpha=!on?0:drop?Mathf.Clamp01((Life-t)*4)*.97f:Mathf.Clamp01(1-t*3.4f)*.2f;
            int i=k*4;
            vertices[i]=p-across*w-along*l;
            vertices[i+1]=p+across*w-along*l;
            vertices[i+2]=p+across*w+along*l;
            vertices[i+3]=p-across*w+along*l;
            byte a=(byte)(255*alpha*Mathf.Lerp(.5f,1,strength));
            for(int j=i;j<i+4;j++) colors[j].a=a;
        }
        mesh.vertices=vertices;
        mesh.colors32=colors;
        mesh.RecalculateBounds();
    }
    void Update()
    {
        age+=Time.deltaTime;
        if(age<Life+Delay) Draw();
        else
        {
            gameObject.SetActive(false);
            if(free.Count<10) free.Enqueue(this);
            else Destroy(gameObject);
        }
    }
    void OnDestroy() { if(mesh) Destroy(mesh); }
}
