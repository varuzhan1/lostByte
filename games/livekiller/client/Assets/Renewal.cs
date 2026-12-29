using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// An old version does not start new games: it shows the button of the update. The newest build is a number in a small public file
// (release/ios/version.json); nothing about the player is sent. Without a network the last known number counts.
public partial class Arena {
    const string Newest="https://raw.githubusercontent.com/varuzhan1/lostByte/feature/livekiller-1.1.0/games/livekiller/release/ios/version.json";
    const string Store="6853152488";
    [Serializable] class Builds { public int testflight,store; }
    int ownBuild,newBuild;      // 0: not known, and then nothing is closed
    bool tester,asking;
    float askedAt=-9999;
    bool Stale=>ownBuild>0&&newBuild>ownBuild;
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LKBuild();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LKTester();
    void KnowBuild(){ownBuild=LKBuild();tester=LKTester()!=0;newBuild=PlayerPrefs.GetInt("newBuild");}
#else
    void KnowBuild(){}
#endif
    void AskVersion(bool now=false){if(ownBuild>0&&!asking&&(now||Time.unscaledTime-askedAt>600))StartCoroutine(Asking());}
    IEnumerator Asking(){
        asking=true;askedAt=Time.unscaledTime;
        using(var req=new UnityWebRequest(Newest,"GET")){
            req.downloadHandler=new DownloadHandlerBuffer();req.timeout=8;req.redirectLimit=0;yield return req.SendWebRequest();
            if(req.result==UnityWebRequest.Result.Success)Heard(req.downloadHandler.text);
        }
        asking=false;
    }
    void Heard(string text){
        Builds b=null;if(text!=null&&text.Length<500)try{b=JsonUtility.FromJson<Builds>(text);}catch(Exception){}
        int n=b==null?-1:tester?b.testflight:b.store;if(n<0||n>99999)return;
        newBuild=n;PlayerPrefs.SetInt("newBuild",n);PlayerPrefs.Save();
    }
    // Never in the middle of a game: the player finishes it and keeps the reward.
    void Renew(){
        if(Stale){if(page==Page.Home||page==Page.Story||page==Page.Modes||page==Page.Day)page=Page.Renewal;}
        else if(page==Page.Renewal)page=Page.Home;
    }
    void RenewalPage(){
        Header(T("Update the game","Обнови игру"));
        Label(new Rect(50,147,840,90),T("A new version is out, this one does not start any more. Your experience, weapons and records stay.","Вышла новая версия, эта больше не запускает игру. Опыт, оружие и рекорды сохранятся."),21,white);
        if(Row(2,T("Update","Обновить"),true))Application.OpenURL(tester?"itms-beta://beta.itunes.apple.com/v1/app/"+Store:"itms-apps://itunes.apple.com/app/id"+Store);
        if(Row(3,asking?T("Checking…","Проверяю…"):T("Check again","Проверить снова")))AskVersion(true);
    }
}
