// The camera of the phone on the creatures: a video is softer, noisier and flatter than a drawn model, and that difference gives a drawing away.
// Set by Art/RoomLens.cs. Off everywhere else: then every function gives back what it got. The soft edge and the noise are made by RoomLens.shader.
#ifndef ROOM_LENS
#define ROOM_LENS
half4 _Lens;             // how much of it, strength of the noise, the darkest value of the video, points of the screen in one point of the video
half4 _LensMore;         // blur of the pictures in levels, a number that changes with every picture of the camera, how far the picture slides while the shutter is open (parts of the screen)
// Works in linear light. Black of a video is never quite black and its white never quite white.
half3 LensSees(half3 lit)
{
    if(_Lens.x<.01) return lit;
    half3 g=sqrt(max(0,lit)); half3 t=lerp(dot(g,half3(.3,.59,.11)).xxx,g,.90); t=_Lens.z+t*(.95-_Lens.z);
    g=lerp(g,t,_Lens.x); return g*g;
}
half4 LensPicture(sampler2D from,float2 uv) { return tex2Dbias(from,float4(uv,0,_LensMore.x*_Lens.x)); }
// The creatures leave a mark in the fourth channel of the picture, so the camera finds them. Nobody else reads it.
half LensMark() { return 1-_Lens.x; }
#endif
