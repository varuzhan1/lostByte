using System;

namespace Rift {
// How a weapon behaves in the hand: the push of a shot, the way back and how far a hasty shot leaves the middle of the reticle.
// The camera is never moved, only the arms and the line of the shot. Nothing is random: the same series always draws the same figure, so it can be learned.
public class Hand {
    public struct Nature { public float up,side,back,stiff,hip,grow,cool,top;
        public Nature(float a,float b,float c,float d,float e,float f,float g,float h){up=a;side=b;back=c;stiff=d;hip=e;grow=f;cool=g;top=h;} }
    // up, side, back: the push against the usual one. stiff: how fast it comes back. The rest in degrees: from the hip, one more shot of a series, the way back in a second, the most.
    static readonly Nature[] All={
        new Nature(1.00f,.50f,1.00f,19,.25f,.30f,1.7f,1.0f),      // Vesper
        new Nature(1.70f,.60f,1.50f,14,.30f,.55f,1.5f,1.1f),      // Marshal
        new Nature( .60f,.55f, .70f,23,.40f,.17f,1.3f,1.3f),      // Hornet
        new Nature( .50f,.60f, .60f,25,.35f,.14f,1.3f,1.2f),      // Prism
        new Nature( .80f,.50f, .90f,20,.40f,.24f,1.4f,1.2f),      // Sable
        new Nature( .95f,.45f,1.00f,19,.40f,.30f,1.5f,1.1f),      // Ranger
        new Nature(1.25f,.40f,1.25f,17,.45f,.38f,1.6f,1.1f),      // Dune
        new Nature(1.00f,.50f,1.10f,18,.45f,.32f,1.5f,1.2f),      // Warden
        new Nature(1.90f,.70f,1.80f,13,.50f,.60f,1.5f,1.3f),      // Bulwark
        new Nature(1.80f,.40f,1.90f,13,.50f,.60f,1.6f,1.1f)};     // Sentinel
    public static Nature Of(int weapon){return All[weapon<0||weapon>=All.Length?0:weapon];}
    // The figure of a series: up first, then to the sides in turn. Lengths up to 1.
    static readonly double[] Across={0,.25,-.30,.45,-.55,.35,.60,-.45,-.65,.50},Along={.55,.85,.90,.75,.70,.90,.60,.80,.55,.75};
    public double heat;        // degrees that the last shots have added
    public double haste;       // degrees per second of the phone, smoothed
    public int series;         // shots without a rest
    double quiet;
    public void Rest(){heat=haste=quiet=0;series=0;}
    // Every frame. The result does not depend on the length of the frames.
    public void Cool(int weapon,double seconds,double turned){
        if(seconds<=0||double.IsNaN(turned))return;
        double full=Math.Min(1,seconds);heat=Math.Max(0,heat-Of(weapon).cool*full);quiet+=full;if(quiet>.45)series=0;
        double now=Math.Min(720,turned/seconds);haste+=(now-haste)*(1-Math.Exp(-14*full));
    }
    // Half of the angle in which a shot can lie now. kick: the part left by the workshop.
    public double Cone(int weapon,bool aim,double kick=1){
        var n=Of(weapon);double fast=Math.Max(0,Math.Min(1,(haste-90)/200))*.6;
        return aim?heat*.40*kick+fast*.5:n.hip+heat*kick+fast;
    }
    // Where the next shot goes, in degrees to the right and up from the middle, and what it adds.
    public void Shot(int weapon,bool aim,double kick,out double right,out double up){
        var n=Of(weapon);double cone=Cone(weapon,aim,kick);int i=series%Across.Length;
        // The first calm shot from the hip lies a little to a side of its own too: the weapon is not at the eye.
        right=cone*Across[i];up=cone*(series==0&&heat<=0?.35:Along[i]);
        heat=Math.Min(n.top,heat+n.grow);series++;quiet=0;
    }
}
}
