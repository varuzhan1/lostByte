using System;

// Original synthesized handling sounds: magazines, latches, cloth. Shots are recordings, see GameAudio.cs; a synthesized shot stands in for a missing file.
// Catalog indices match Emitter.Defaults and LK-W01..10. All times in seconds.
public static class EquipmentSound {
    public const int Rate=24000, Count=11, Variants=3, Swatter=10;
    public const float ReloadTime=1.6f;      // the same as reloadSeconds in Balance.json
    public enum Cue { Fire, Reload, Complete, Empty, Equip, Unequip, Switch, Inspect, Mechanical, Material }
    struct Voice {
        public readonly double duration,weight,bite,tail,metal,cycle,scatter;
        public readonly int impacts;
        public Voice(double length,double body,double attack,double air,double ring,double action,int strikes,double spread) {
            duration=length;weight=body;bite=attack;tail=air;metal=ring;cycle=action;impacts=strikes;scatter=spread;
        }
    }
    static readonly Voice[] profiles={
        new Voice(.32,178,.80,.26,2420,.038,2,.004), // W01 compact, hard slide
        new Voice(.57,118,.96,.52,1840,.089,3,.014), // W02 bright cylinder chatter
        new Voice(.19,209,.48,.16,1370,.029,1,.003), // W03 muted, very short
        new Voice(.23,244,.91,.21,3070,.044,2,.009), // W04 crisp and hollow
        new Voice(.41,129,.68,.35,1230,.061,3,.007), // W05 coarse, loose action
        new Voice(.29,191,.86,.28,2630,.033,2,.006), // W06 dry snap
        new Voice(.50,104,.76,.45,1670,.081,2,.013), // W07 wide low end
        new Voice(.34,157,.56,.27,1060,.049,3,.004), // W08 boxy polymer
        new Voice(.71, 94,.71,.64, 930,.218,5,.026), // W09 diffuse onset, pump
        new Voice(.94, 80,.99,.75,2190,.332,2,.019), // W10 sharp attack, long trail
        new Voice(.30,140,.40,.40,1480,.030,2,.006)  // W00 the fly swatter: thin plastic and air
    };
    const double Step=2*Math.PI/Rate;
    static readonly double[] length={0,1.50,.18,.11,.25,.20,.30,.52,.17,.21};
    // A struck part rings in several unrelated tones that die at different speeds; cloth and sliding parts are filtered noise.
    static readonly double[] modes={1,1.47,2.09,2.76,3.91}, share={.30,.24,.18,.13,.09};
    static void Strike(float[] data,Random random,double time,double hz,double strength,double decay,double fabric=0){
        int start=(int)(time*Rate),end=Math.Min(data.Length,start+(int)(6*decay*Rate));
        double smooth=0,deep=0;
        var tune=new double[modes.Length];
        for(int m=0;m<tune.Length;m++)tune[m]=Math.Min(Rate*.42,hz*modes[m]*(.96+.08*random.NextDouble()))*Step;
        for(int i=start;i<end;i++){
            double t=(i-start)/(double)Rate,noise=random.NextDouble()*2-1;
            smooth+=(noise-smooth)*.30;deep+=(smooth-deep)*.05;
            double ring=0;
            for(int m=0;m<tune.Length;m++)ring+=share[m]*Math.Sin(tune[m]*(i-start))*Math.Exp(-t*(1+m*.9)/decay);
            double hit=ring+.55*(noise-smooth)*Math.Exp(-t*900)+.8*deep*Math.Exp(-t*60);      // tone, contact, weight
            double swell=Math.Min(1,t/(.0005+.03*fabric))*Math.Exp(-t/decay);
            data[i]+=(float)(strength*(hit*(1-fabric)*Math.Min(1,t/.0003)+(smooth-deep)*1.3*fabric*swell));
        }
    }
    static void Blast(float[] data,Voice v,Random rng,int id) {
        double phase=0,low=0,tail=0,thump=0;
        for(int i=0;i<data.Length;i++){
            double t=i/(double)Rate,n=rng.NextDouble()*2-1;
            low+=(n-low)*(.11+v.bite*.86*Math.Exp(-t*30));
            tail+=(low-tail)*.19;
            thump+=(tail-thump)*.075;
            phase+=Step*v.weight*(.59+.81*Math.Exp(-t*55));
            double body=(.34*Math.Sin(phase)+.19*Math.Sin(phase*1.94)+thump*3)*Math.Exp(-t*12/v.duration*.45);
            double crack=(low-.58*tail)*Math.Exp(-t*47)*1.34;
            double air=tail*v.tail*2.8*Math.Exp(-t*4.3/v.duration);
            data[i]=(float)((body+crack+air)*Math.Min(1,t/.0005));
        }
        for(int j=0;j<v.impacts;j++){
            double delay=(j+rng.NextDouble()*.35)*v.scatter;
            Strike(data,rng,delay,v.metal*(.3+.16*j),.26,.006+v.scatter*.25);
        }
        Strike(data,rng,v.cycle,v.metal,.23,.009);
        if(id==8||id==9){
            Strike(data,rng,v.cycle+.045,v.metal,.78,.045,.93);
            Strike(data,rng,v.cycle+.17,v.metal*.81,.43,.015);
        }
    }
    // Air through the holes of the net: a short band of noise that rises and falls with the speed of the hand.
    static void Whoosh(float[] data,Random rng,int variation){
        double a=0,b=0,c=0,phase=0;
        for(int i=0;i<data.Length;i++){
            double t=i/(double)data.Length,n=rng.NextDouble()*2-1,speed=Math.Exp(-Math.Pow((t-.52)*(4.6+.4*variation),2));
            double cut=.05+.38*speed;a+=(n-a)*cut;b+=(a-b)*cut;c+=(b-c)*.03;
            phase+=Step*(170+260*speed+20*variation);
            data[i]=(float)(((b-c)*3.4+.10*Math.Sin(phase)*speed)*speed*1.3);
        }
    }
    static void Mechanism(float[] data,Voice v,Random rng,Cue cue){
        double hz=v.metal,offset=Math.Min(.07,v.cycle);
        int strikes=v.impacts;
        switch(cue){
            case Cue.Reload:      // the times are parts of the ResourceRestore clip: frame / 60
                const double T=ReloadTime;
                Strike(data,rng,.02,hz,.5,.06,.97);
                if(v.impacts==3&&v.metal>1800||v.impacts==5){      // rounds go in one after another
                    for(int j=0;j<4;j++){Strike(data,rng,(.31+.16*j)*T,hz*.8,.35,.03,.9);Strike(data,rng,(.345+.16*j)*T,hz*(.62+.05*j),.55,.014);}
                    break;
                }
                Strike(data,rng,.235*T,hz*1.2,.5,.010);      // the latch
                Strike(data,rng,.27*T+offset*.4,hz,.55,.06,.93);      // the magazine slides out
                Strike(data,rng,.63*T,hz,.45,.05,.93);
                Strike(data,rng,.70*T,hz*.55,.95,.022);      // the new one is in
                Strike(data,rng,.75*T+offset*.3,hz*.9,.4,.011);break;
            case Cue.Complete:
                Strike(data,rng,0,hz*.56,.72,.016);
                Strike(data,rng,.025+offset,hz,.53,.01);break;
            case Cue.Empty: Strike(data,rng,0,hz*1.1,.73,.006);break;
            case Cue.Equip:
                Strike(data,rng,0,hz,.76,.052,.97);
                Strike(data,rng,.13+offset,hz,.46,.009);break;
            case Cue.Unequip:
                Strike(data,rng,.002,hz*.46,.39,.016);
                Strike(data,rng,.028,hz,.96,.041,.96);break;
            case Cue.Switch:
                Strike(data,rng,.01,hz,.88,.06,.98);
                Strike(data,rng,.15,hz*.72,.44,.01);
                Strike(data,rng,.19+offset,hz,.29,.006);break;
            case Cue.Inspect:
                for(int i=0;i<strikes;i++)Strike(data,rng,.06+i*.32/strikes,hz,.46,.012);
                Strike(data,rng,.28,hz,.74,.054,.94);break;
            case Cue.Mechanical: Strike(data,rng,0,hz*.64,.6,.02);break;
            case Cue.Material: Strike(data,rng,0,hz,.8,.043,.92-hz/25000);break;
        }
    }
    public static float[] Generate(int id,Cue cue,int variation=0){
        if((uint)id>=Count || (uint)variation>=Variants || (uint)cue>=length.Length)
            throw new ArgumentOutOfRangeException();
        Voice v=profiles[id];
        var rng=new Random(707+id*811+(int)cue*19+variation);
        var data=new float[(int)(Rate*(cue==Cue.Fire?v.duration:length[(int)cue]))];
        if(id==Swatter&&cue==Cue.Fire)Whoosh(data,rng,variation);
        else if(cue==Cue.Fire)Blast(data,v,rng,id);
        else Mechanism(data,v,rng,cue);
        float peak=.00001f;
        for(int i=0;i<data.Length;i++){
            float s=data[i],fade=Math.Min(1f,(data.Length-1-i)/240f);
            data[i]=s/(1+Math.Abs(s))*fade;
            peak=Math.Max(peak,Math.Abs(data[i]));
        }
        float gain=(cue==Cue.Fire?.70f:cue==Cue.Material?.21f:.36f)/peak;
        for(int i=0;i<data.Length;i++)data[i]*=gain;
        return data;
    }
    public static bool Accept(long id,ref long last){
        if(id<=last)return false;
        last=id;return true;
    }
}
