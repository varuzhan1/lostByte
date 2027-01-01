using System;
using System.Collections.Generic;
using UnityEngine;
using Rift;

// The shop, the arsenal, the question before a purchase, videos on request, the history of the coins.
// Prices, the wallet and the rights live in Core (Shop, Wallet, Progress): the pages only ask them.
public partial class Arena {
    enum Shelf { Guns, Skins, Parts, Supply, Coins }
    Shelf shelf;
    Page shopBack;
    int look;                             // the paint that is tried on
    string picked;                        // the improvement that is looked at
    Rect stageAt;                         // where the weapon can be turned
    // ---------- opening and closing ----------
    void OpenArsenal(){viewing=weapon;page=Page.Gear;Face();Show(gunRoll,viewing==Emitter.Swatter?0:viewing+1,At(0,0,0,205).height,At(0,0,0,16).height,At(0,0,0,711).height);}
    void Show(Roll roll,int i,float size,float gap,float window){roll.area=default;roll.most=1e6f;roll.at=Mathf.Max(0,i*(size+gap)-(window-size)/2);roll.speed=0;}
    void Face(){rig.around=new Vector2(-68,6);rig.zoom=1;spin=0;touchedAt=Time.unscaledTime;}
    void OpenStore(Shelf s,Page back){
        if(page!=Page.Store)shopBack=back;
        shelf=s;page=Page.Store;Face();shelfRoll.at=shelfRoll.speed=0;
        if(s!=Shelf.Guns&&!Owns(viewing))viewing=weapon;
        look=PaintOf(viewing);picked=null;if(s!=Shelf.Parts)Show(shelfRoll,s==Shelf.Skins?look:viewing==Emitter.Swatter?0:viewing+1,At(0,0,232,0).width,At(0,0,14,0).width,At(0,0,1078,0).width);
    }
    void CloseShop(){
        order=null;
        if(page==Page.Store&&shopBack==Page.Gear){int was=viewing;OpenArsenal();viewing=was;}
        else{viewing=weapon;page=page==Page.Store&&shopBack==Page.Story?Page.Story:Page.Home;}
    }
    // An improvement that can be bought now for this weapon.
    bool Affords(int gun){
        if(!Owns(gun))return false;
        foreach(string part in Shop.Lines(config.weapons[gun])){int p=progress.Price(shop,gun,part);if(p>0&&(p<=progress.Coins||progress.tickets>0))return true;}
        return false;
    }
    int Upgrades(int gun,out int most){
        int n=0;most=0;foreach(string part in Shop.Lines(config.weapons[gun])){n+=progress.Level(gun,part);for(int i=0;shop.Cost(gun,part,i)>0;i++)most++;}
        return n;
    }
    // ---------- the question before a purchase ----------
    class Order { public string name,button;public int price,gun=-1,paint;public Func<bool> pay;public Action then; }
    Order order;
    void Ask(Order o){order=o;}
    void Question(){
        if(order==null)return;
        onQuestion=true;var o=order;int have=progress.Coins,left=have-o.price;bool can=left>=0;
        Box(Whole,night,.76f);var r=At(446,190,780,560);Nine(r,plate,1);Nine(r,plate,1);
        Say(At(480,215,712,62),can?T("Confirm the purchase","Подтверди покупку"):T("Not enough coins","Не хватает монет"),44,white,true,true);
        if(o.gun>=0)Thumb(At(490,285,250,150),o.gun,o.paint,white);
        Say(At(o.gun>=0?750:480,300,o.gun>=0?430:712,120),o.name,34,white);
        void Line(int i,string name,int n,Color c){
            float y=452+i*47;Say(At(500,y,360,44),name,28,HudTheme.Second,false);
            float s=At(0,0,0,38).height;var p=At(905,y,260,44);Pic(new Rect(p.x,p.center.y-s/2,s,s),MenuArt.Sign("CoinS"),white);Say(new Rect(p.x+s*1.2f,p.y,p.width-s,p.height),Sum(n),32,c,false);
        }
        Line(0,T("Price","Цена"),o.price,white);Line(1,T("Balance","Баланс"),have,white);
        if(can){
            Line(2,T("Left after the purchase","Останется после покупки"),left,HudTheme.Highlight);
            if(Tile(At(480,620,340,100),T("Cancel","Отмена"),34))order=null;
            else if(Tile(At(852,620,340,100),o.button??T("Buy","Купить"),36,true)){
                order=null;      // a second tap finds nothing to pay for
                if(o.pay()){Keep();Tune();Log("purchase",o.price,o.name);o.then?.Invoke();}
            }
        }else{
            Line(2,T("Missing","Не хватает"),-left,HudTheme.Highlight);
            Gauge(At(500,598,672,12),have/(float)o.price,HudTheme.Fill);
            bool video=Offers("shop"),waits=page==Page.Pause;      // a game that waits is not left from here
            if(Tile(At(480,628,video?216:waits?712:340,96),T("Close","Закрыть"),30))order=null;
            else if(!waits&&Tile(At(video?712:852,628,video?256:340,96),T("Play on","Продолжить игру"),32,!video)){order=null;viewing=weapon;page=Page.Story;}
            else if(video&&Tile(At(984,628,208,96),"▶ "+Plus(shop.economy.Ad("shop").coins),34,true))Watch("shop",0,Guid.NewGuid().ToString("N"),null);
        }
        onQuestion=false;
    }
    // ---------- videos that the player asks for ----------
    // A build for players has no network of advertisers: Ready is false and none of these buttons exists.
    IAds ads=new NoShop();
    bool watching;
    bool Offers(string kind)=>ads.Ready&&!watching&&progress.VideosLeft(shop.economy,kind,Now)>0;
    void Watch(string kind,int basis,string token,Action<int> then){
        if(!Offers(kind)||progress.Granted(token))return;
        int n=progress.VideoCoins(shop.economy,kind,basis);watching=true;
        ads.Show(token,done=>{
            watching=false;if(!done||!progress.Grant(shop.economy,kind,token,n,Now))return;
            Keep();Sfx(Fx.Coin);Feel(Haptic.Light);Log("video_reward",n,kind);then?.Invoke(n);
        });
    }
    // ---------- the shop ----------
    static readonly string[] shelves={"Rapid","Brush","Speed","Shield","Play"};
    string Named(Shelf s)=>s==Shelf.Guns?T("Weapons","Оружие"):s==Shelf.Skins?T("Skins","Скины"):s==Shelf.Parts?T("Upgrades","Улучшения"):s==Shelf.Supply?T("Supplies","Запасы"):T("Get coins","Получить монеты");
    void StorePage(){
        if(shelf>=Shelf.Supply)Box(Whole,night);
        Top();stageAt=At(55,240,1090,490);
        for(int i=0;i<(ads.Ready?5:4);i++){
            var p=At(55+i*262,165,250,66);var r=Deep(p);bool on=i==(int)shelf;Nine(r,on?plateHot:plate,1);
            float s=r.height*.62f;Pic(new Rect(r.x+r.height*.22f,r.center.y-s/2,s,s),MenuArt.Sign(shelves[i]),on?night:white);
            Say(new Rect(r.x+r.height*.92f,r.y,r.width-r.height*1.1f,r.height),Named((Shelf)i),28,on?night:white,false);
            if(Press(p)&&!on){int was=viewing;OpenStore((Shelf)i,shopBack);if((Shelf)i!=Shelf.Guns&&Owns(was))viewing=was;look=PaintOf(viewing);return;}
        }
        if(shelf==Shelf.Coins){Videos();return;}
        if(shelf==Shelf.Supply){Supplies();return;}
        Say(At(60,250,620,60),shelf==Shelf.Skins?T(shop.skins[look].en,shop.skins[look].ru):Called(viewing),52,white,false,true);
        Say(At(60,312,620,34),shelf==Shelf.Guns?Facts(config.weapons[viewing]).Replace("     ","   "):shelf==Shelf.Skins?Called(viewing)+"   ·   "+Rare(shop.skins[look].rare):T("Improvements ","Улучшений ")+Upgrades(viewing,out int all)+" / "+all,24,HudTheme.Second,false);
        if(shelf!=Shelf.Guns){
            // Another weapon of the player.
            if(Tile(At(60,365,84,72),"Back",white))Another(-1);
            if(Tile(At(156,365,84,72),"Next",white))Another(1);
        }
        if(shelf==Shelf.Guns)Guns();else if(shelf==Shelf.Skins)Skins();else Parts();
    }
    void Another(int step){
        int n=config.weapons.Length,i=viewing;do i=(i+step+n)%n;while(!Owns(i)&&i!=viewing);
        viewing=i;look=PaintOf(i);picked=null;Face();
    }
    // The line of things under the weapon. draw gets the place of a thing; the chosen one is returned when it changes.
    int Line(int count,int chosen,Action<int,Rect> draw){
        var r=At(55,748,1078,137);float w=At(0,0,232,0).width,gap=At(0,0,14,0).width;shelfRoll.area=r;shelfRoll.most=count*(w+gap)-gap-r.width;int hit=-1;
        r=Even(r);GUI.BeginGroup(r);grouped=true;
        for(int i=0;i<count;i++){
            var p=new Rect(i*(w+gap)-shelfRoll.at,0,w,r.height);if(p.x>r.width||p.x+w<0)continue;
            var q=Deep(p);Card(q,i==chosen);draw(i,q);if(Press(p))hit=i;
        }
        GUI.EndGroup();grouped=false;
        if(hit>=0)Reach(shelfRoll,hit*(w+gap),hit*(w+gap)+w,r.width);
        return hit;
    }
    // Under a thing: its price, a tick for what belongs to the player, a lock for what asks for a deed.
    void Tag(Rect r,int price,bool own,bool on,bool closed){
        var low=Inside(r,.06f,.70f,.88f,.26f);float s=low.height;
        if(own){Pic(new Rect(low.center.x-s/2,low.y,s,s),MenuArt.Sign("Check"),on?HudTheme.Highlight:HudTheme.Off);return;}
        string n=Sum(price);float w=s*1.15f+n.Length*s*.56f,x=low.center.x-w/2;
        Pic(new Rect(x,low.y,s,s),MenuArt.Sign("CoinS"),white);Write(text,new Rect(x+s*1.15f,low.y,w,s),n,Mathf.Max(8,Mathf.RoundToInt(s*.92f)),white,false);
        if(closed){float k=r.height*.24f;var at=new Rect(r.xMax-k*1.35f,r.y+k*.35f,k,k);Pic(at,shackle,white);Pic(at,lockArt,white);}
    }
    static int Shelved(int i)=>i==0?Emitter.Swatter:i-1;      // the swatter comes first
    void Guns(){
        int at=viewing==Emitter.Swatter?0:viewing+1;
        int hit=Line(config.weapons.Length,at,(i,r)=>{int g=Shelved(i);Thumb(Inside(r,.08f,.06f,.84f,.62f),g,PaintOf(g),white);Tag(r,shop.Price(g),Owns(g),g==weapon,false);});
        if(hit>=0&&hit!=at){viewing=Shelved(hit);Face();}
        Say(At(1155,690,462,44),Slot(viewing)+Handling(config.weapons[viewing]),22,HudTheme.Second);
        MainGun(At(1155,748,462,137));
    }
    // The swatter is always in the first hand, the second place belongs to one bought weapon.
    string Slot(int g)=>g==Emitter.Swatter?T("Slot 1, always with you. ","Слот 1, всегда с тобой. "):g==progress.Second(story)?T("Slot 2. ","Слот 2. "):"";
    // Buy, choose or chosen: the same button in the shop and in the arsenal.
    void MainGun(Rect r){
        int g=viewing;
        if(!Owns(g)){
            int cost=shop.Price(g);
            if(Price(r,T("BUY","КУПИТЬ"),cost,48,true))Ask(new Order{name=Called(g),price=cost,gun=g,pay=()=>progress.Buy(story,shop,g),then=()=>Unveil(g)});
        }else if(g==weapon)Price(r,T("EQUIPPED","ЭКИПИРОВАНО"),0,42,false);
        else if(Price(r,T("EQUIP","ЭКИПИРОВАТЬ"),0,42,true)){Take(g);Feel(Haptic.Switch);}
    }
    void Skins(){
        int gun=viewing;string on=progress.Skin(shop,gun);
        int hit=Line(shop.skins.Length,look,(i,r)=>{var s=shop.skins[i];Thumb(Inside(r,.08f,.06f,.84f,.62f),gun,i,white);Tag(r,s.price,progress.Owns(s,gun),s.id==on,!progress.Worthy(s));});
        if(hit>=0)look=hit;
        var c=shop.skins[look];bool own=progress.Owns(c,gun),worthy=progress.Worthy(c);var b=At(1155,748,462,137);
        if(!own&&c.deed)Say(At(1155,690,462,44),Condition(c)+":  "+Sum(Mathf.Min(c.need,progress.Reached(c)))+" / "+Sum(c.need),24,worthy?HudTheme.Highlight:white);
        else Say(At(1155,690,462,44),T("Only the look changes","Меняется только вид, не сила"),22,HudTheme.Second);
        if(!own){
            int n=look;
            if(Price(b,worthy?T("BUY","КУПИТЬ"):"",c.price,48,worthy)&&worthy)Ask(new Order{name=T(c.en,c.ru)+"\n"+Called(gun),price=c.price,gun=gun,paint=n,pay=()=>progress.Buy(story,shop,gun,c.id),then=()=>{Put(gun,c.id);Sfx(Fx.Unlock);Feel(Haptic.Victory);}});
        }else if(c.id==on)Price(b,T("EQUIPPED","ЭКИПИРОВАНО"),0,42,false);
        else if(Price(b,T("EQUIP","ЭКИПИРОВАТЬ"),0,42,true)){Put(gun,c.id);Feel(Haptic.Switch);}
    }
    void Put(int gun,string skin){if(progress.Wear(story,shop,gun,skin)){worn[gun]=null;Keep();}}
    static string SignOf(string part)=>part=="power"?"Target":part=="recoil"?"Recoil":part=="reload"?"Loop":part=="magazine"?"Rapid":"Speed";
    void Parts(){
        var raw=config.weapons[viewing];var lines=Shop.Lines(raw);int at=Mathf.Max(0,Array.IndexOf(lines,picked));picked=lines[at];int gun=viewing;
        int hit=Line(lines.Length,at,(i,r)=>{
            var p=shop.Find(lines[i]);int n=progress.Level(gun,p.id);Sign(Inside(r,.04f,.12f,.30f,.52f),SignOf(p.id),white);
            Say(Inside(r,.35f,.08f,.62f,.56f),T(p.en,p.ru),24,white,false);for(int k=0;k<p.cost.Length;k++)Gauge(Inside(r,.08f+k*.29f,.78f,.26f,.09f),k<n?1:0,HudTheme.Fill);
        });
        if(hit>=0){picked=lines[hit];at=hit;}
        var part=shop.Find(picked);int level=progress.Level(gun,picked),cost=progress.Price(shop,gun,picked);var now=progress.Tuned(shop,raw,gun);
        Card(At(1155,250,462,478));
        Say(At(1180,268,412,56),T(part.en,part.ru),40,white,false,true);
        Say(At(1180,326,412,32),T("Level ","Уровень ")+level+" / "+part.cost.Length,24,HudTheme.Second,false);
        Say(At(1180,376,412,30),T("Now","Сейчас"),22,HudTheme.Second,false);Say(At(1180,406,412,44),Value(picked,now),30,white,false);
        var b=At(1155,748,462,137);
        if(cost<0){Say(At(1180,480,412,60),T("The last level is reached","Достигнут последний уровень"),24,HudTheme.Highlight,false);Price(b,T("MAXIMUM","МАКСИМУМ"),0,42,false);return;}
        var next=shop.Tune(raw,id=>progress.Level(gun,id)+(id==picked?1:0));string what=picked;
        Say(At(1180,468,412,30),T("After","После"),22,HudTheme.Second,false);Say(At(1180,498,412,44),Value(picked,next),30,HudTheme.Highlight,false);
        Say(At(1180,560,412,30),T("Gain","Прирост"),22,HudTheme.Second,false);Say(At(1180,590,412,44),Gain(picked,now,next),34,HudTheme.Highlight,false);
        if(progress.tickets>0)Say(At(1180,660,412,40),T("Free improvements: ","Улучшения даром: ")+progress.tickets,22,white,false);
        bool gratis=cost>progress.Coins&&progress.tickets>0;
        if(gratis){if(Price(b,T("IMPROVE FOR FREE","УЛУЧШИТЬ ДАРОМ"),0,36,true)&&progress.Buy(story,shop,raw,gun,what,level))Improved();}
        else if(Price(b,T("IMPROVE","УЛУЧШИТЬ"),cost,42,true))Ask(new Order{name=T(part.en,part.ru)+"  "+(level+1)+"\n"+Called(gun),button=T("Improve","Улучшить"),price=cost,gun=gun,paint=PaintOf(gun),pay=()=>progress.Buy(story,shop,raw,gun,what,level),then=Improved});
    }
    void Improved(){Keep();Tune();Sfx(Fx.Level);Feel(Haptic.Event);}
    // What one more level gives, as the player will feel it.
    string Gain(string part,Emitter a,Emitter b){
        string Less(double x,double y)=>"-"+Mathf.RoundToInt((float)(100*(1-y/x)))+"%";
        return part=="power"?"+"+(b.power-a.power):part=="magazine"?"+"+(b.magazine-a.magazine):part=="recoil"?Less(a.kick,b.kick):part=="reload"?Less(a.reload,b.reload):Less(a.cooldown,b.cooldown);
    }
    void Videos(){
        var e=shop.economy;string[] kinds={"shop"};
        for(int i=0;i<kinds.Length;i++){
            string kind=kinds[i];var r=At(300,300+i*190,1072,166);Card(r);int left=progress.VideosLeft(e,kind,Now);bool kit=kind=="kit",full=kit&&progress.pack>=Progress.PackMost;
            Sign(Inside(r,.02f,.14f,.14f,.72f),kit?"Shield":"Play",white);
            Say(Inside(r,.18f,.14f,.44f,.36f),kit?T("One more medkit","Дополнительная аптечка"):T("Watch a video","Посмотреть видео"),34,white,false);
            Say(Inside(r,.18f,.52f,.44f,.30f),full?T("The bag is full","Сумка полна"):T("Left today: ","Осталось сегодня: ")+left+" / "+e.Ad(kind).most,24,HudTheme.Second,false);
            var b=Inside(r,.66f,.16f,.31f,.68f);bool can=Offers(kind)&&!full;
            if(kit){if(Tile(b,"▶ +1",40,can)&&can)Watch(kind,0,Guid.NewGuid().ToString("N"),null);}
            else if(Price(b,"▶",e.Ad(kind).coins,40,can)&&can)Watch(kind,0,Guid.NewGuid().ToString("N"),null);
        }
    }
    // ---------- the arsenal ----------
    void GearPage(){
        Top();stageAt=At(420,165,1197,400);
        var r=At(55,175,345,711);float h=At(0,0,0,205).height,gap=At(0,0,0,16).height;int count=config.weapons.Length,hit=-1;
        gunRoll.area=r;gunRoll.most=count*(h+gap)-gap-r.height;
        r=Even(r);GUI.BeginGroup(r);grouped=true;
        for(int i=0;i<count;i++){
            var p=new Rect(0,i*(h+gap)-gunRoll.at,r.width,h);if(p.y>r.height||p.y+h<0)continue;int g=Shelved(i);bool own=Owns(g);
            var q=Deep(p);Card(q,g==viewing);Thumb(Inside(q,.06f,.05f,.88f,.60f),g,PaintOf(g),own?white:new Color(1,1,1,.55f));
            Say(Inside(q,.06f,.68f,own?.70f:.50f,.26f),Called(g),26,white,false);
            float s=q.height*.19f;var mark=new Rect(q.xMax-s*1.5f,q.y+q.height*.72f,s,s);
            if(own){if(g==weapon)Pic(mark,MenuArt.Sign("Check"),HudTheme.Highlight);if(Affords(g))Say(new Rect(q.xMax-s*1.6f,q.y+s*.25f,s*1.2f,s*1.2f),"+",40,HudTheme.Highlight);}
            else{
                string n=Sum(shop.Price(g));float w=s*(1.15f+n.Length*.54f),x=q.xMax-w-s*.5f;Pic(new Rect(x,mark.y,s,s),MenuArt.Sign("CoinS"),white);Write(text,new Rect(x+s*1.15f,mark.y,w,s),n,Mathf.Max(8,Mathf.RoundToInt(s*.86f)),white,false);
                var k=new Rect(q.xMax-s*1.6f,q.y+s*.35f,s*1.1f,s*1.1f);Pic(k,shackle,white);Pic(k,lockArt,white);
            }
            if(Press(p))hit=g;
        }
        GUI.EndGroup();grouped=false;
        if(hit>=0&&hit!=viewing){viewing=hit;Face();int i=hit==Emitter.Swatter?0:hit+1;Reach(gunRoll,i*(h+gap),i*(h+gap)+h,r.height);}
        var raw=config.weapons[viewing];bool mine=Owns(viewing);var gun=mine?progress.Tuned(shop,raw,viewing):raw;int level=Upgrades(viewing,out int most);
        Say(At(440,572,360,60),Called(viewing),54,white,false,true);
        Say(At(810,586,330,36),(mine?T(shop.skins[PaintOf(viewing)].en,shop.skins[PaintOf(viewing)].ru)+"   ·   "+level+" / "+most:T("Not bought yet","Ещё не куплено")),24,HudTheme.Second,false);
        Bars(gun);
        if(mine){
            if(Tile(At(1155,652,148,80),T("Improve","Улучшить"),28,Affords(viewing))){OpenStore(Shelf.Parts,Page.Gear);return;}
            if(Tile(At(1312,652,148,80),T("Skins","Скины"),28)){OpenStore(Shelf.Skins,Page.Gear);return;}
        }
        if(Tile(At(1469,652,148,80),T("Gloves","Перчатки"),28)){fitting=progress.Glove(shop);page=Page.Gloves;return;}
        MainGun(At(1155,748,462,137));
    }
    int topPower,topRound,topPace;
    // Lines of the real numbers of the weapon with its improvements; the longest line is the best of the whole arsenal.
    void Bars(Emitter g){
        if(topPower==0)foreach(var w in config.weapons){topPower=Mathf.Max(topPower,Mathf.CeilToInt(w.power*1.3f));if(w.mode==FireMode.Swing)continue;topRound=Mathf.Max(topRound,Mathf.CeilToInt(w.magazine*1.3f));topPace=Mathf.Max(topPace,7200/w.cooldown);}
        int row=0;
        void Bar(string sign,string name,float part,string value){
            float y=640+row++*50;Sign(At(440,y,52,46),sign,white);Say(At(505,y,215,46),name,24,HudTheme.Second,false);
            var r=At(728,y+14,270,18);for(int k=0;k<3;k++)Gauge(new Rect(r.x+k*r.width/3,r.y,r.width/3-2,r.height),Mathf.Clamp01(part*3-k),HudTheme.Fill);
            Say(At(1010,y,130,46),value,24,white,false);
        }
        Bar("Target",T("Damage","Урон"),(float)g.power/topPower,Say(g.power));
        if(g.mode==FireMode.Swing){
            float pause=g.cooldown/120f;Bar("Speed",T("Swing speed","Скорость взмаха"),Mathf.Clamp01(.35f/pause),Number(pause)+T(" s"," с"));Bar("Hand",T("Reach","Дальность"),.35f,T("1.4 m","1,4 м"));return;
        }
        int pace=Mathf.RoundToInt(7200f/g.cooldown);float reload=(float)(config.balance.reloadSeconds*g.reload);
        Bar("Speed",T("Fire rate","Темп огня"),(float)pace/topPace,Say(pace));
        Bar("Recoil",T("Recoil control","Контроль отдачи"),1-.65f*(float)g.kick,Say(Mathf.RoundToInt((float)(1-g.kick)*100)," %"));
        Bar("Loop",T("Reload","Перезарядка"),(float)config.balance.reloadSeconds*.6f/reload,Number(reload)+T(" s"," с"));
        Bar("Rapid",T("Magazine","Магазин"),(float)g.magazine/topRound,Say(g.magazine));
    }
    // ---------- the history of the coins ----------
    class Slip { public string name,date,kind;public int n; }
    readonly List<Slip> notes=new List<Slip>();
    int noteAt;
    bool notesRu,bought;                  // bought: only purchases
    Page historyBack;
    void OpenHistory(){historyBack=page;page=Page.History;noteAt=0;Collect();}
    // The small sums of one game become one line.
    void Collect(){
        notes.Clear();notesRu=ru;var games=new Dictionary<string,Slip>();var log=progress.wallet.log;
        for(int i=log.Count-1;i>=0;i--){
            var e=log[i];if(e.n==0||bought&&!e.Purchase)continue;
            string date=e.at!=null&&e.at.Length>=16&&DateTime.TryParse(e.at,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var t)&&t.Year>2000?t.ToString("dd.MM.yyyy  HH:mm"):"";
            bool game=e.kind==Wallet.Enemy||e.kind==Wallet.Boss||e.kind==Wallet.Goal;
            if(game){
                string key=e.source+"|"+date;if(games.TryGetValue(key,out var had)){had.n+=e.n;continue;}
                games[key]=new Slip();
            }
            var n=game?games[e.source+"|"+date]:new Slip();n.n=e.n;n.date=date;n.kind=Sort(e);n.name=Title(e);notes.Add(n);
        }
    }
    string Sort(Entry e)=>e.Purchase?T("Purchase","Покупка"):e.kind==Wallet.Ad?T("Video","Видео"):e.kind==Wallet.Gift?T("Present","Подарок"):e.kind==Wallet.Migration?T("Transfer","Перенос"):e.kind==Wallet.Honour||e.kind==Wallet.Task?T("Reward","Награда"):T("Game","Игра");
    string Title(Entry e){
        string item=e.item??"";
        if(e.kind==Wallet.Weapon)return Called(Mathf.Max(0,Story.Gun(item)));
        if(e.kind==Wallet.Supply)return Named(item);
        if(e.kind==Wallet.Glove){var g=shop.Hand(item);return T("Gloves: ","Перчатки: ")+(g==null?item:T(g.en,g.ru));}
        if(e.kind==Wallet.Skin||e.kind==Wallet.Upgrade){
            int at=item.IndexOf(':');string gun=at>0?Called(Mathf.Max(0,Story.Gun(item.Substring(0,at)))):"",id=item.Substring(at+1);
            if(e.kind==Wallet.Skin){var s=shop.Paint(id);return gun+": "+(s==null?id:T(s.en,s.ru));}
            var p=shop.Find(id);return gun+": "+(p==null?id:T(p.en,p.ru))+" "+e.link;
        }
        if(e.kind==Wallet.Task){var d=life.Find(item);return d==null?T("All the tasks of the day","Все задания дня"):T(d.en,d.ru);}
        if(e.kind==Wallet.Honour){var h=Array.Find(life.honours,x=>x.id==item);return h==null?item:T(h.en,h.ru);}
        if(e.kind==Wallet.Gift)return T("Present of the day","Подарок дня");if(e.kind==Wallet.Ad)return T("Video on request","Видео по желанию");
        if(e.kind==Wallet.Migration)return T("Points of the earlier version","Монеты прежней версии");if(e.kind==Wallet.Duel)return T("Duel","Дуэль");
        var q=Array.Find(story.quests,x=>x.id==e.source)??Array.Find(modes.quests,x=>x.id==e.source);return q==null?T("Fly swarm","Атака мух"):q.Extra?Name(q):q.id+"  "+Name(q);
    }
    void HistoryPage(){
        if(notesRu!=ru)Collect();
        Header(T("History of coins","История монет"));const int rows=6;
        if(notes.Count==0)Label(new Rect(50,150,860,40),T("Nothing yet: coins are given for games.","Пока пусто: монеты даются за игры."),18,white);
        for(int i=0;i<rows&&noteAt+i<notes.Count;i++){
            var n=notes[noteAt+i];float y=136+i*42;Box(new Rect(50,y,862,38),panel,.75f);
            Label(new Rect(62,y,380,38),n.name,16,white);Label(new Rect(450,y,120,38),n.kind,14,HudTheme.Second);Label(new Rect(580,y,170,38),n.date,14,HudTheme.Second);
            Pic(new Rect(768,y+8,22,22),MenuArt.Sign("CoinS"),white);Label(new Rect(796,y,110,38),Plus(n.n),18,n.n<0?white:HudTheme.Highlight);
        }
        if(Btn(new Rect(50,398,230,49),bought?T("All operations","Все операции"):T("Only purchases","Только покупки"))){bought=!bought;noteAt=0;Collect();}
        if(noteAt>0&&Btn(new Rect(300,398,130,49),T("Newer","Новее")))noteAt=Mathf.Max(0,noteAt-rows);
        if(noteAt+rows<notes.Count&&Btn(new Rect(440,398,130,49),T("Older","Старее")))noteAt+=rows;
        if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))page=historyBack==Page.Store?Page.Store:historyBack;
    }
#if UNITY_EDITOR||LK_CAPTURE||LK_HARNESS
    // Stands for a network of advertisers in checks and pictures. It is not compiled into a build for players.
    public sealed class TestAds : IAds {
        public bool ready=true,answer=true;public int shown;public bool hold;public Action<bool> waiting;
        public bool Ready=>ready;
        public void Show(string token,Action<bool> done){shown++;if(hold)waiting=done;else done(answer);}
    }
#endif
}
