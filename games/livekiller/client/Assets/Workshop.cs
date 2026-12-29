using System.Collections.Generic;
using UnityEngine;
using Rift;

// The difficulty, the experience after a game, improvements and paints of the weapons.
public partial class Arena {
    Shop shop;
    int grade;                       // the chosen difficulty; a game keeps the one it began with
    Emitter[] tuned;                 // the weapons of a solo game with their improvements; a duel takes config.weapons
    Income income;                   // of the last game
    readonly List<int> prizes=new List<int>();
    Grade Hard=>config.balance.grades[grade];
    Emitter Gun=>duel||tuned==null?config.weapons[weapon]:tuned[weapon];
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
        if(duel||solo==null||!solo.campaign)return;
        var got=progress.Add(solo,shop);if(!got.fresh)return;      // the same game is never paid twice
        income=got;foreach(int g in got.guns)prizes.Add(g);
        if(reward<0&&prizes.Count>0){reward=prizes[0];rewardAt=Time.unscaledTime+2.8f;}
        Keep();
    }
    void EndGame(){
        Settled();if(mission==null)return;
        newBest=income!=null&&income.record;record=progress.Of(mission.quest.id).best;
        if(result>0&&chosen+1<story.quests.Length&&story.quests[chosen]==quest)chosen++;
    }
    // Every source by its name: nothing is hidden behind one number.
    string Paid(){
        if(income==null)return "";
        string s=T("Experience +","Опыт +")+income.total+":";
        void Add(string name,int n){if(n>0)s+="   "+name+" "+n;}
        Add(T("flies","мухи"),income.kills);Add(T("rooms","комнаты"),income.rooms);Add(T("series","серии"),income.bonus);Add(T("mission","задание"),income.goal);Add(T("first victory","первая победа"),income.first);
        if(solo!=null&&solo.grade.xp!=1)s+="   ("+Named(solo.grade)+" x"+Number((float)solo.grade.xp)+")";
        return s;
    }
    string NextGun(){
        var n=shop.Next(progress.xp);
        return n==null?T("All the weapons are open","Всё оружие открыто"):T("Next weapon: ","Следующее оружие: ")+Called(Story.Gun(n.gun))+"   "+progress.xp+" / "+n.xp;
    }
    float NextPart(){
        var n=shop.Next(progress.xp);if(n==null)return 1;
        int from=0;foreach(var g in shop.gates)if(g.xp<n.xp&&g.xp>from)from=g.xp;
        return (progress.xp-from)/(float)(n.xp-from);
    }
    // An improvement that can be bought now for this weapon.
    bool Affords(int gun){
        if(!Owns(gun))return false;
        foreach(string part in Shop.Lines(config.weapons[gun])){int p=progress.Price(shop,gun,part);if(p>0&&p<=progress.Points)return true;}
        return false;
    }
    void Offer(Rect r){
        bool can=Affords(weapon);
        if(Btn(r,can?T("Improvement ready","Доступно улучшение"):T("Workshop","Мастерская"),can)){viewing=weapon;OpenShop(Page.Workshop);}
    }
    Page shopBack;
    void OpenShop(Page p){if(page!=Page.Workshop&&page!=Page.Paint)shopBack=page;picked=null;look=0;if(p==Page.Paint){string worn=progress.Skin(shop,viewing);look=System.Array.FindIndex(shop.skins,s=>s.id==worn);}page=p;}
    void CloseShop(){viewing=shopBack==Page.Gear?viewing:weapon;page=shopBack;}

    // ---------- improvements ----------
    string picked;
    // The same on every phone: a comma in Russian, a point in English.
    string Number(float n){string s=n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);return ru?s.Replace('.',','):s;}
    string Value(string part,Emitter g){
        if(part=="swing")return T("pause between blows ","пауза между ударами ")+Number(g.cooldown/120f)+T(" s"," с");
        if(part=="recoil")return T("kick ","отдача ")+Mathf.RoundToInt((float)g.kick*100)+"%,  "+Mathf.RoundToInt(7200f/g.cooldown)+T(" shots per minute"," выстр./мин");
        if(part=="reload")return T("reload ","перезарядка ")+Number((float)(config.balance.reloadSeconds*g.reload))+T(" s"," с");
        return T("magazine ","магазин ")+g.magazine;
    }
    void WorkshopPage(){
        var raw=config.weapons[viewing];var lines=Shop.Lines(raw);
        if(picked==null||System.Array.IndexOf(lines,picked)<0)picked=lines[0];
        Header(T("Workshop   ","Мастерская   ")+Called(viewing));
        Label(new Rect(50,134,860,26),T("Points: ","Очки: ")+progress.Points+T("     Points come with the experience. Spending them does not lower the experience and closes nothing.","     Очки приходят вместе с опытом. Их трата не уменьшает опыт и ничего не закрывает."),15,white);
        for(int i=0;i<lines.Length;i++){
            var p=shop.Find(lines[i]);int n=progress.Level(viewing,p.id);string dots="";for(int k=0;k<p.cost.Length;k++)dots+=k<n?"●":"○";
            if(Btn(new Rect(50,172+i*58,370,50),T(p.en,p.ru)+"   "+dots,p.id==picked))picked=p.id;
        }
        var part=shop.Find(picked);int level=progress.Level(viewing,picked),cost=progress.Price(shop,viewing,picked);
        var now=progress.Tuned(shop,raw,viewing);
        Title(new Rect(470,168,440,38),T(part.en,part.ru),26,white,false);
        Label(new Rect(470,210,440,24),T("Now:  ","Сейчас:  ")+Value(picked,now),17,white);
        if(cost<0)Label(new Rect(470,240,440,26),T("The last level is reached","Достигнут последний уровень"),17,cyan);
        else{
            var next=shop.Tune(raw,id=>progress.Level(viewing,id)+(id==picked?1:0));
            Label(new Rect(470,238,440,24),T("After:  ","После:  ")+Value(picked,next),17,cyan);
            bool can=cost<=progress.Points;
            if(!can)Label(new Rect(470,268,440,24),T("Not enough points: ","Не хватает очков: ")+(cost-progress.Points),16,orange);
            if(Btn(new Rect(470,300,300,52),T("Improve for ","Улучшить за ")+cost,can)&&can&&progress.Buy(story,shop,raw,viewing,picked,level)){Keep();Tune();Sfx(Fx.Level);Feel(Haptic.Event);}
        }
        if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))CloseShop();
    }

    // ---------- paints ----------
    int look;
    readonly Skin[] worn=new Skin[Emitter.Swatter+1];
    Skin Painted(int gun){
        if(page==Page.Paint&&gun==viewing)return shop.skins[look];
        return worn[gun]??(worn[gun]=shop.Paint(progress.Skin(shop,gun)));
    }
    string Condition(Skin s)=>s.goal=="kills"?T("Destroy flies","Уничтожь мух"):s.goal=="sick"?T("Destroy infected flies","Уничтожь заражённых мух"):s.goal=="hard"?T("Win missions at the hard level","Пройди заданий на высокой сложности"):
        s.goal=="stars"?T("Collect stars","Собери звёзд"):s.goal=="chapter1"?T("Win missions of chapter 1","Пройди заданий первой главы"):s.goal=="chapter2"?T("Win missions of chapter 2","Пройди заданий второй главы"):T("From the beginning","С самого начала");
    void PaintPage(){
        Header(T("Paints   ","Раскраски   ")+Called(viewing));
        string on=progress.Skin(shop,viewing);
        for(int i=0;i<shop.skins.Length;i++){
            var s=shop.skins[i];bool earned=progress.Earned(s);var r=new Rect(50,138+i*42,300,37);
            if(i==look)Box(new Rect(r.x-3,r.y-3,r.width+6,r.height+6),cyan,.55f);
            if(Btn(r,T(s.en,s.ru)+(s.id==on?"   ✓":""),s.id==on))look=i;
            if(!earned){Box(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),ink,.55f);var k=new Rect(r.x+r.width-34,r.y+5,27,27);Pic(k,shackle,Color.white);Pic(k,lockArt,Color.white);}
        }
        var c=shop.skins[look];bool can=progress.Earned(c);
        Title(new Rect(470,118,440,38),T(c.en,c.ru),26,can?white:orange);
        Label(new Rect(50,396,430,24),Condition(c)+(c.need>0?":  "+Mathf.Min(c.need,progress.Reached(c))+" / "+c.need:""),16,can?cyan:orange);
        Label(new Rect(50,420,430,26),T("Only the look changes, not the strength.","Меняется только вид, не сила."),15,white);
        if(can&&c.id!=on&&Btn(new Rect(490,398,240,49),T("Put on","Нанести"),true)&&progress.Wear(story,shop,viewing,c.id)){worn[viewing]=null;Keep();Feel(Haptic.Event);}
        if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))CloseShop();
    }
}
