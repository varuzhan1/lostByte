using System.Collections.Generic;
using UnityEngine;
using Rift;

// The difficulty, the experience after a game, improvements and paints of the weapons.
public partial class Arena {
    Shop shop;
    int grade;                       // the chosen difficulty; a game keeps the one it began with
    Emitter[] tuned;                 // the weapons of a solo game with their improvements; a duel takes config.weapons
    Income income;                   // of the last game
    Grade Hard=>config.balance.grades[grade];
    Emitter Gun=>duel||hunting||tuned==null?config.weapons[weapon]:tuned[weapon];
    string Named(Grade g)=>T(g.en,g.ru);
    void Grade(int n){grade=n;PlayerPrefs.SetInt("grade",n);PlayerPrefs.Save();}
    void Tune(){
        if(tuned==null)tuned=new Emitter[config.weapons.Length];
        for(int i=0;i<tuned.Length;i++)tuned[i]=progress.Tuned(shop,config.weapons[i],i);
    }
    // The hand, the sound and the picture go at the pace of the improved weapon.
    void Fit(){
        var g=Gun;rig.kick=(float)g.kick;rig.recover=(float)g.recover;
        WeaponAudioController.ReloadTime=(float)(config.balance.reloadSeconds*g.reload);
    }
    // ---------- after a game ----------
    void Settled(){
        if(duel||hunting||solo==null||!solo.campaign)return;
        var got=progress.Add(solo,shop,Now);if(!got.fresh)return;      // the same game is never paid twice
        if(solo.done)Log(solo.outcome==1?"win":"loss",solo.tick/Match.Rate,quest!=null?quest.id:"swarm");foreach(var d in got.duties)Log("duty",0,d.id);foreach(var h in got.honours)Log("honour",0,h.id);
        income=got;Gather(got);if(!solo.done)owed=0;      // a game that was left shows no page
        Keep();if(cloud!=null)StartCoroutine(Share(mission));
    }
    void EndGame(){
        Settled();if(mission==null)return;
        newBest=income!=null&&income.record;record=mission.quest.Extra?progress.Of(mission.quest.mode,true).score:progress.Of(mission.quest.id).best;
        if(result>0&&chosen+1<story.quests.Length&&progress.Open(story.quests,chosen+1)&&story.quests[chosen]==quest)Choose(chosen+1);
    }
    // Every source by its name: nothing is hidden behind one number.
    string Paid(){
        if(income==null)return "";
        string s=T("Experience +","Опыт +")+income.total+":";
        void Add(string name,int n){if(n>0)s+="   "+name+" "+n;}
        Add(T("flies","мухи"),income.kills);Add(T("rooms","комнаты"),income.rooms);Add(T("series","серии"),income.bonus);Add(T("mission","задание"),income.goal);Add(T("first victory","первая победа"),income.first);Add(T("task of the day","задание дня"),income.tasks);
        if(solo!=null&&solo.grade.xp!=1)s+="   ("+Named(solo.grade)+" x"+Number((float)solo.grade.xp)+")";
        return s;
    }
    // The same on every phone: a comma in Russian, a point in English.
    string Number(float n){string s=n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);return ru?s.Replace('.',','):s;}
    string Value(string part,Emitter g){
        if(part=="swing")return T("pause between blows ","пауза между ударами ")+Number(g.cooldown/120f)+T(" s"," с");
        if(part=="power")return T("damage ","урон ")+g.power;
        if(part=="recoil")return T("kick ","отдача ")+Mathf.RoundToInt((float)g.kick*100)+"%,  "+Mathf.RoundToInt(7200f/g.cooldown)+T(" shots per minute"," выстр./мин");
        if(part=="reload")return T("reload ","перезарядка ")+Number((float)(config.balance.reloadSeconds*g.reload))+T(" s"," с");
        return T("magazine ","магазин ")+g.magazine;
    }
    // ---------- paints ----------
    readonly Skin[] worn=new Skin[Emitter.Swatter+1];
    Skin Painted(int gun){
        if(page==Page.Store&&shelf==Shelf.Skins&&gun==viewing)return shop.skins[look];
        return worn[gun]??(worn[gun]=shop.Paint(progress.Skin(shop,gun)));
    }
    string Condition(Skin s)=>s.goal=="kills"?T("Destroy flies","Уничтожь мух"):s.goal=="sick"?T("Destroy infected flies","Уничтожь заражённых мух"):s.goal=="hard"?T("Win missions at the hard level","Пройди заданий на высокой сложности"):
        s.goal=="stars"?T("Collect stars","Собери звёзд"):s.goal=="chapter1"?T("Win missions of chapter 1","Пройди заданий первой главы"):s.goal=="chapter2"?T("Win missions of chapter 2","Пройди заданий второй главы"):s.goal=="chapter3"?T("Win missions of chapter 3","Пройди заданий третьей главы"):s.goal=="gold"?T("Destroy golden flies","Уничтожь золотых мух"):s.goal=="weeks"?T("Take the presents of a whole week","Забери подарки целой недели"):T("From the beginning","С самого начала");
    string Rare(int n)=>n==3?T("Legendary","Легендарная"):n==2?T("Epic","Эпическая"):n==1?T("Rare","Редкая"):T("Common","Обычная");
    // ---------- gloves ----------
    int fitting;      // the gloves that are looked at: the hands wear them at once, also the closed ones
    void GlovePage(){
        Header(T("Gloves","Перчатки"));
        for(int i=0;i<shop.gloves.Length;i++){
            var g=shop.gloves[i];bool own=progress.Earned(g);var r=new Rect(50,142+i*52,250,45);
            if(i==fitting)Box(new Rect(r.x-3,r.y-3,r.width+6,r.height+6),cyan,.55f);
            if(Btn(r,T(g.en,g.ru)+(i==progress.Glove(shop)?"   ✓":""),i==progress.Glove(shop)))fitting=i;
            if(!own){var k=new Rect(r.x+r.width-32,r.y+9,27,27);Pic(k,shackle,Color.white);Pic(k,lockArt,Color.white);}
        }
        var c=shop.gloves[fitting];bool can=progress.Earned(c);
        Label(new Rect(50,302,300,24),T("Coins: ","Монеты: ")+progress.Coins,15,white);
        Label(new Rect(50,404,430,24),can?T("Yours","Твои"):c.cost>0?T("Price: ","Цена: ")+c.cost+(c.cost>progress.Coins?T("   not enough: ","   не хватает: ")+(c.cost-progress.Coins):""):T("Win missions of chapter 3","Пройди заданий третьей главы")+":  "+Mathf.Min(c.need,progress.Reached(c.goal))+" / "+c.need,16,can?cyan:orange);
        Label(new Rect(50,426,430,24),T("Only the look changes, not the strength.","Меняется только вид, не сила."),15,white);
        if(can&&fitting!=progress.Glove(shop)&&Btn(new Rect(490,398,240,49),T("Put on","Надеть"),true)&&progress.PutOn(shop,c.id)){Keep();Feel(Haptic.Event);}
        if(!can&&c.cost>0&&Btn(new Rect(490,398,240,49),T("Buy for ","Купить за ")+c.cost,true))Ask(new Order{name=T("Gloves: ","Перчатки: ")+T(c.en,c.ru),price=c.cost,pay=()=>progress.Buy(shop,c.id),then=()=>{progress.PutOn(shop,c.id);Keep();Sfx(Fx.Level);Feel(Haptic.Event);}});
        if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))OpenArsenal();
    }
}
