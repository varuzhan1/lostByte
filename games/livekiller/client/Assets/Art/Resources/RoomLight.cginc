// The light of the real room, set by Art/RoomLight.cs. Phones that measure it (ARKit environment probes) give a picture of the room all around;
// everywhere else the usual room of every shader stays, so nothing here is needed for the game.
#ifndef ROOM_LIGHT
#define ROOM_LIGHT
samplerCUBE _RoomCube;
half4 _RoomLift;      // the brightness that makes the middle of the picture a usual one, the number of its blurred levels, 1 for eight-bit pictures, how much of it is shown
half4 _RoomKey;       // the way to the brightest place of the room, how sure it is
half4 _RoomTurn;      // the turn of the game against the map of the phone
half3 RoomSeen(half3 usual,half3 d,half blur)
{
    if(_RoomLift.w<.01) return usual;
    half3 c=texCUBElod(_RoomCube,float4(d.x*_RoomTurn.x-d.z*_RoomTurn.y,d.y,d.x*_RoomTurn.y+d.z*_RoomTurn.x,blur*_RoomLift.y)).rgb;
    c=lerp(c,c*c,_RoomLift.z)*_RoomLift.x;
    return lerp(usual,min(c,5),_RoomLift.w);
}
half3 RoomKey(half3 usual) { return normalize(lerp(usual,_RoomKey.xyz,_RoomKey.w)); }
#endif
