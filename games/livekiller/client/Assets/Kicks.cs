using System;
using UnityEngine;
using Rift;

// The kick with the real foot: when the camera looks for it, what the player sees, hears and feels, the page of the settings and the stock of kicks and medkits.
// The rules are in Core/Kick.cs, the picture comes from Sensors/Step.cs.
public partial class Arena {
    bool footing=true;                   // the choice of the player
    readonly Stride stride=new Stride();
    readonly Sight sight=new Sight();
    bool stepping;                       // the camera is looking for the foot now
    int footSeen,footDeep,footMiss;float footAt=-9;
    bool FootOn=>footing&&feed.Feet&&solo!=null&&solo.campaign&&!hunting&&!duel;
    // Only while it can be of use: it costs battery and warmth.
    bool Watches(out double floor){
        floor=0;if(!FootOn||!solo.CanKick||thermal>=2||blind||view.transform.forward.y>-.62f)return false;
        bool found=false;foreach(var s in solo.walls)if(s.place==Place.Floor&&!s.guess&&(!found||s.y<floor)){floor=s.y;found=true;}
        if(!found)return false;
        var me=transform.position;foreach(var u in solo.units)if(solo.Underfoot(u)&&new Vector2((float)u.x-me.x,(float)u.z-me.z).magnitude<1.7f+(float)u.size*.5f)return true;
        return false;
    }
    void Kicks(){
        bool now=Watches(out double floor);
        if(!now){if(stepping)stride.Clear();stepping=false;return;}
        stepping=true;
        if(!feed.Step(floor,thermal>0||effective==0,sight))return;
        if(sight.feet>0)footSeen++;if(feed.StepDeep)footDeep++;
        if(!stride.Push(sight))return;
        var b=solo.Kick(stride.way,stride.points);if(b==null){footMiss++;return;}
        stride.hits++;footAt=Time.time;if(progress.Charge(solo))Keep();
        var at=new Vector3((float)b.x,(float)b.y,(float)b.z);
        sound.Play(Fx.Kick,at);Feel(b.effect==Effect.Boss?Haptic.Light:Haptic.Kick);
        if(b.effect==Effect.Crush||b.effect==Effect.Stun)Wound(b.unit,at,b.points,b.dead);
        else{
            pops[nextPop]=new Pop{at=at,points=b.points,many=solo.Multiplier,since=Time.time};nextPop=(nextPop+1)%pops.Length;
            if(b.unit.kin.armour<.7)sound.Play(Fx.Shell,at);
            if(actors.TryGetValue(b.unit,out var go))go.GetComponent<Fly>().Struck();
            if(!traces)traces=Marks.Make();traces.Crumbs(at,(Vector3.up+new Vector3((float)b.dx,0,(float)b.dz)).normalized);
        }
        solo.stomps.Clear();
    }
    // ---------- the screen of a fight ----------
    // The boot is white while there are kicks, green while a still foot is seen: now a light move counts.
    void FootHud(){
        if(!FootOn)return;
        bool can=solo.feet>0;var c=!can?HudTheme.Off:Time.time-footAt<.35f||stepping&&stride.Ready?HudTheme.Highlight:white;c.a=can?Quiet:.6f;
        Pic(Panel(330,208,46,46),MenuArt.Sign("Boot"),c);Shade(Panel(376,204,50,54),Say(solo.feet),Letters(30),c,true);
        if(FootTest)Shade(new Rect(480-230,pads.Y(941)-34,460,30),FootNumbers(false),11,cyan);
    }
    // ---------- stocks ----------
    static readonly string[] supplies={"kick","kit"};
    string Named(string kind)=>kind=="kick"?T("Kicks","Удары ногой"):T("Medkits","Аптечки");
    // A game that waits sees the new stock at once.
    void Stocked(){if(solo!=null&&!hunting&&!duel)progress.Equip(solo);Keep();}
    void Restock(string kind)=>Ask(new Order{name=kind=="kick"?T("One kick with the foot","Один удар ногой"):T("One medkit","Одна аптечка"),price=shop.economy.Supply(kind),pay=()=>progress.Supply(shop,kind),then=()=>{Stocked();Sfx(Fx.Coin);Feel(Haptic.Light);}});
    bool Lacks(string kind)=>progress.Stock(kind)<Progress.PackMost;
    void Video(string kind){if(Lacks(kind))Watch(kind,0,Guid.NewGuid().ToString("N"),n=>Stocked());}
    void Supplies(){
        for(int i=0;i<supplies.Length;i++){
            string kind=supplies[i];var r=At(180,290+i*225,1312,200);Card(r);bool lacks=Lacks(kind);
            Pic(In(Inside(r,.02f,.12f,.13f,.76f),1),MenuArt.Sign(kind=="kick"?"Boot":"Kit"),white);
            Say(Inside(r,.17f,.10f,.40f,.30f),Named(kind)+"   "+progress.Stock(kind)+" / "+Progress.PackMost,36,white,false,true);
            Say(Inside(r,.17f,.44f,.40f,.46f),kind=="kick"?T("Move your foot lightly to an enemy on the floor. Only a hit is spent.","Легко двинь стопой к противнику на полу. Тратится при попадании."):
                T("Spent only when it really heals, after the medkits of the mission.","Тратится, только когда лечит, после аптечек задания."),23,HudTheme.Second,false);
            bool video=ads.Ready;var b=Inside(r,video?.59f:.70f,.20f,video?.23f:.27f,.60f);
            if(!lacks){Price(b,T("FULL","ПОЛНЫЙ"),0,30,false);continue;}
            if(Price(b,T("BUY","КУПИТЬ"),shop.economy.Supply(kind),video?30:38,true))Restock(kind);
            if(video){bool can=Offers(kind);if(Tile(Inside(r,.83f,.20f,.15f,.60f),"▶ +1",34,can)&&can)Video(kind);}
        }
    }
    // The same two stocks in a pause, never during the fight.
    void PauseStock(){
        if(solo==null||!solo.campaign)return;
        for(int i=0;i<supplies.Length;i++){
            string kind=supplies[i];float y=149+i*78;Pic(new Rect(456,y+4,42,42),MenuArt.Sign(kind=="kick"?"Boot":"Kit"),white);
            Label(new Rect(508,y,190,50),Named(kind)+"  "+progress.Stock(kind)+" / "+Progress.PackMost,17,white);
            if(!Lacks(kind)){Label(new Rect(704,y,208,50),T("Full","Полный запас"),16,cyan);continue;}
            var b=new Rect(704,y,ads.Ready?124:208,50);bool buy=Btn(b,"+1            "+shop.economy.Supply(kind));Pic(new Rect(b.center.x-10,b.center.y-10,20,20),MenuArt.Sign("CoinS"),white);if(buy)Restock(kind);
            if(Offers(kind)&&Btn(new Rect(836,y,76,50),"▶ +1"))Video(kind);
        }
        Label(new Rect(456,306,456,26),T("Balance: ","Баланс: ")+Sum(progress.Coins),16,cyan);
    }
    // ---------- the page of the settings ----------
    void FootPage(){
        Header(T("Kick with your foot","Удар ногой"));
        if(Btn(new Rect(50,140,330,50),footing?T("Experiment:  on","Эксперимент:  вкл."):T("Experiment:  off","Эксперимент:  выкл."),footing)){footing=!footing;stride.Clear();Save();}
        Label(new Rect(410,136,500,132),T("In a mission point the camera at your foot and the enemy on the floor. Stand still, then move the foot lightly to it. No stamping, no jumping, no strength. Look around first: people, pets and furniture must not be near.",
            "В задании наведи камеру на свою стопу и противника на полу. Постой спокойно и легко двинь стопой к нему. Не топай, не прыгай и не бей с силой. Сначала осмотрись: рядом не должно быть людей, питомцев и мебели."),16,white);
        Label(new Rect(50,200,340,68),T("The picture is processed only on this phone and is not kept.","Картинка обрабатывается только на этом телефоне и не сохраняется."),14,cyan);
        if(FootTest){
            Label(new Rect(50,272,860,112),FootNumbers(true),15,cyan);
            if(Btn(new Rect(50,398,330,49),T("Count from zero","Считать с нуля"))){stride.Forget();footSeen=footDeep=footMiss=0;}
        }
        if(Btn(new Rect(745,398,167,49),T("Close","Закрыть"),true)){Save();page=Page.Controls;}
    }
    // ---------- numbers for the check on a phone ----------
    // Only for testers and in a build for diagnostics. They live in the memory until the game is closed: no pictures, nothing is sent.
    bool FootTest=>config.diagnostics||tester;
    float numbersAt=-9;string numbers="",brief="";
    string FootNumbers(bool all){
        if(Time.unscaledTime-numbersAt>.5f||numbers==""){
            numbersAt=Time.unscaledTime;int n=Mathf.Max(1,stride.pictures);var no=stride.no;
            brief=(stepping?T("LOOKING","СМОТРЮ"):T("OFF","ЖДУ"))+T("   foot ","   стопа ")+footSeen*100/n+"%"+T("   moves ","   движений ")+stride.moves+T("   hits ","   попаданий ")+stride.hits+T("   refused ","   отказов ")+(no[0]+no[1]+no[2]+no[3]+no[4]+no[5]);
            numbers=T("Pictures ","Снимков ")+stride.pictures+T("     foot seen ","     стопа видна ")+footSeen*100/n+"%"+T("     with LiDAR ","     с LiDAR ")+footDeep*100/n+"%"+T("     mask ","     маска ")+Mathf.RoundToInt((float)stride.sure*100)+"%"
                +T("\nMoves ","\nДвижений ")+stride.moves+T("     hits ","     попаданий ")+stride.hits+T("     misses ","     промахов ")+footMiss+T("     fastest ","     быстрейшее ")+stride.best.ToString("0.0")+T(" m/s"," м/с")
                +T("\nRefused: walking ","\nОтказы: ходьба ")+no[0]+T(", camera ",", камера ")+no[1]+T(", slow ",", медленно ")+no[2]+T(", short ",", коротко ")+no[3]+T(", jump ",", скачок ")+no[4]+T(", long ",", долго ")+no[5];
        }
        return all?numbers:brief;
    }
}
