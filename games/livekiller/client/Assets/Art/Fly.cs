using UnityEngine;
using System.Collections.Generic;

// Moves one fly: beating wings and a restless body while it lives, a tumbling fall after the last hit.
public sealed class Fly : MonoBehaviour
{
    public Transform body, left, right, plateL, plateR;
    public bool sitting, open;
    float spread;
    public int kind;
    const float Life=.85f;
    Stack<GameObject> home;
    Vector3 speed;
    float clock, fall=-1;
    public bool Falling => fall>=0;

    // The root keeps the place used for aiming; only the body inside it turns.
    public void Wake(float phase) { fall=-1; clock=phase; sitting=open=false; spread=0; Pose(); }
    public void Fall(Stack<GameObject> pool)
    {
        home=pool; fall=0;
        speed=transform.position.normalized*1.2f+Vector3.up*1.1f+Vector3.right*(clock%2<1?.7f:-.7f);
    }
    public void Finish()
    {
        if(!Falling) return;
        fall=-1; gameObject.SetActive(false); home.Push(gameObject);
    }
    void Pose()
    {
        float t=clock, heavy=kind==4||kind==6?.5f:1;
        if(kind==5) { body.localRotation=Quaternion.identity; body.localScale=Vector3.one*.001f*(1+.025f*Mathf.Sin(t*4.2f)); return; }
        if(kind==6)
        {
            spread=Mathf.MoveTowards(spread,open?1:0,Time.deltaTime*3.2f);
            plateL.localRotation=Quaternion.Euler(-14*spread,-46*spread,-20*spread);
            plateR.localRotation=Quaternion.Euler(-14*spread,46*spread,20*spread);
        }
        if(sitting)
        {
            // Wings folded over the back; now and then it cleans them and turns a little.
            body.localRotation=Quaternion.Euler(0,26*Mathf.Sin(t*.7f)+5*Mathf.Sin(t*6),0);
            Beat(Mathf.Repeat(t,2.3f)<.25f?14*Mathf.Sin(t*60):4);
            return;
        }
        // Head to the player and tilted down: the back, the wings and the striped belly stay visible.
        body.localRotation=Quaternion.Euler(-27+7*Mathf.Sin(t*2.3f)*heavy,31*Mathf.Sin(t*.9f)+9*Mathf.Sin(t*3.7f)*heavy,9*Mathf.Sin(t*2.9f)*heavy);
        Beat(Mathf.Sin(t*(kind==4||kind==6?95:140))*34+8);
    }
    void Beat(float angle)
    {
        if(!left) return;
        left.localRotation=Quaternion.Euler(0,0,-angle);
        right.localRotation=Quaternion.Euler(0,0,angle);
    }
    void Update()
    {
        float dt=Time.deltaTime;
        clock+=dt;
        if(!Falling) { Pose(); return; }
        fall+=dt;
        speed+=Vector3.down*9.8f*dt;
        transform.position+=speed*dt;
        body.localRotation*=Quaternion.Euler(430*dt,150*dt,290*dt);
        Beat(52);
        if(fall>=Life) Finish();
    }
}
