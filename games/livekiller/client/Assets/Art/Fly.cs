using UnityEngine;
using System.Collections.Generic;

// Moves one fly: beating wings and a restless body while it lives, a tumbling fall after the last hit.
public sealed class Fly : MonoBehaviour
{
    public Transform body, left, right;
    public int kind;
    const float Life=.85f;
    Stack<GameObject> home;
    Vector3 speed;
    float clock, fall=-1;
    public bool Falling => fall>=0;

    // The root keeps the place used for aiming; only the body inside it turns.
    public void Wake(float phase) { fall=-1; clock=phase; Pose(); }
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
        float t=clock, heavy=kind==4?.5f:1;
        // Head to the player and tilted down: the back, the wings and the striped belly stay visible.
        body.localRotation=Quaternion.Euler(-27+7*Mathf.Sin(t*2.3f)*heavy,31*Mathf.Sin(t*.9f)+9*Mathf.Sin(t*3.7f)*heavy,9*Mathf.Sin(t*2.9f)*heavy);
        Beat(Mathf.Sin(t*(kind==4?95:140))*34+8);
    }
    void Beat(float angle)
    {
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
