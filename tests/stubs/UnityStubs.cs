// Minimal numeric stand-ins for UnityEngine types so pure-math code can be run under mono.
// Conventions match Unity: Euler/AngleAxis/LookRotation formulas, Cross is the standard formula.
using System;
namespace UnityEngine {
  public struct Vector3 {
    public float x, y, z;
    public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    public static Vector3 zero => new Vector3(0,0,0);
    public static Vector3 right => new Vector3(1,0,0);
    public static Vector3 up => new Vector3(0,1,0);
    public static Vector3 forward => new Vector3(0,0,1);
    public float this[int i] { get { return i==0?x:(i==1?y:z); } set { if(i==0)x=value; else if(i==1)y=value; else z=value; } }
    public float magnitude => (float)Math.Sqrt(x*x+y*y+z*z);
    public float sqrMagnitude => x*x+y*y+z*z;
    public Vector3 normalized { get { float m = magnitude; return m > 1e-9f ? this / m : zero; } }
    public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
    public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
    public static Vector3 operator -(Vector3 a) => new Vector3(-a.x,-a.y,-a.z);
    public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x*s,a.y*s,a.z*s);
    public static Vector3 operator *(float s, Vector3 a) => a*s;
    public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x/s,a.y/s,a.z/s);
    public static float Dot(Vector3 a, Vector3 b) => a.x*b.x+a.y*b.y+a.z*b.z;
    public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y*b.z-a.z*b.y, a.z*b.x-a.x*b.z, a.x*b.y-a.y*b.x);
    public static float Distance(Vector3 a, Vector3 b) => (a-b).magnitude;
    public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b-a)*t; }
  }
  public struct Quaternion {
    public float x, y, z, w;
    public Quaternion(float x, float y, float z, float w) { this.x=x; this.y=y; this.z=z; this.w=w; }
    public static Quaternion identity => new Quaternion(0,0,0,1);
    public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
      a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y, a.w*b.y+a.y*b.w+a.z*b.x-a.x*b.z,
      a.w*b.z+a.z*b.w+a.x*b.y-a.y*b.x, a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z);
    public static Vector3 operator *(Quaternion q, Vector3 v) {
      Vector3 u = new Vector3(q.x,q.y,q.z); float s = q.w;
      return u*(2f*Vector3.Dot(u,v)) + v*(s*s-Vector3.Dot(u,u)) + Vector3.Cross(u,v)*(2f*s);
    }
    public static Quaternion AngleAxis(float deg, Vector3 axis) {
      axis = axis.normalized; float h = deg*Mathf.Deg2Rad*0.5f; float s=(float)Math.Sin(h);
      return new Quaternion(axis.x*s,axis.y*s,axis.z*s,(float)Math.Cos(h));
    }
    public static Quaternion LookRotation(Vector3 forward, Vector3 up) {
      Vector3 f = forward.normalized; Vector3 r = Vector3.Cross(up, f).normalized; Vector3 u = Vector3.Cross(f, r);
      float m00=r.x,m01=u.x,m02=f.x, m10=r.y,m11=u.y,m12=f.y, m20=r.z,m21=u.z,m22=f.z;
      float tr = m00+m11+m22; Quaternion q;
      if (tr > 0f) { float s=(float)Math.Sqrt(tr+1f)*2f; q=new Quaternion((m21-m12)/s,(m02-m20)/s,(m10-m01)/s,0.25f*s); }
      else if (m00>m11&&m00>m22) { float s=(float)Math.Sqrt(1f+m00-m11-m22)*2f; q=new Quaternion(0.25f*s,(m01+m10)/s,(m02+m20)/s,(m21-m12)/s); }
      else if (m11>m22) { float s=(float)Math.Sqrt(1f+m11-m00-m22)*2f; q=new Quaternion((m01+m10)/s,0.25f*s,(m12+m21)/s,(m02-m20)/s); }
      else { float s=(float)Math.Sqrt(1f+m22-m00-m11)*2f; q=new Quaternion((m02+m20)/s,(m12+m21)/s,0.25f*s,(m10-m01)/s); }
      return q;
    }
  }
  public static class Mathf {
    public const float Deg2Rad = 0.0174532925f, PI = 3.14159265f;
    public static float Clamp01(float v) => v<0?0:(v>1?1:v);
    public static float Clamp(float v,float a,float b) => v<a?a:(v>b?b:v);
    public static float Sqrt(float v) => (float)Math.Sqrt(v);
    public static float Tan(float v) => (float)Math.Tan(v);
    public static float Abs(float v) => Math.Abs(v);
  }
  public enum Handedness_Dummy {}
}
public enum Handedness { None = 0, Left = 1, Right = 2 }
