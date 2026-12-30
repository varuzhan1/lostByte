// The distance of the real room in every point of the picture, only from phones with LiDAR (Sensors/Spatial.cs). Off everywhere else.
#ifndef ROOM_DEPTH
#define ROOM_DEPTH
UNITY_DECLARE_TEX2D_FLOAT(_RoomDepth);
float4x4 _RoomView;      // from the screen to the picture of the camera
float _RoomDepthOn;
// 0 in front of the real things, 1 behind them, soft in between: seven centimetres are left for the errors of the measurement.
float RoomHides(float4 screen)
{
    if(_RoomDepthOn<.5) return 0;
    float2 uv=mul(float4(screen.xy/screen.w,1,1),_RoomView).xy;
    float real=UNITY_SAMPLE_TEX2D(_RoomDepth,uv).r;
    return real<.05?0:saturate((screen.w-real-.07)/.05);
}
#endif
