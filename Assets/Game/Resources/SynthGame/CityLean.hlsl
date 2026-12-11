// Depth lean (DepthLean.cs): where a world point is drawn. Everything is pushed along the
// screen's right axis, away from the view's centre, in proportion to its height above the floor
// the camera follows (the player's), so tall things lean outward and drops pull inward while
// that floor stays put. Only clip positions (and the dither, which must follow the drawn pixel)
// use it; lighting, fog and shadows keep the true world position. Off when _CityLean.w is 0.
#ifndef CITY_LEAN_INCLUDED
#define CITY_LEAN_INCLUDED

float4 _CityLean;       // xyz view centre (world), w strength (0 = off)
float4 _CityLeanAxis;   // xyz the screen's right axis (world), w the reference floor height

float3 CityLean(float3 positionWS)
{
    float height = -positionWS.z - _CityLeanAxis.w;
    float along = dot(positionWS - _CityLean.xyz, _CityLeanAxis.xyz);
    return positionWS + _CityLeanAxis.xyz * (_CityLean.w * height * along);
}

float4 CityLeanClip(float3 positionWS)
{
    return TransformWorldToHClip(CityLean(positionWS));
}

#endif
