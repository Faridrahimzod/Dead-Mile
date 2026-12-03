using UnityEngine;

namespace DeadMile
{
    public sealed class ZombieView : MonoBehaviour
    {
        public int Id; public Vector3 Target; public float Yaw;
        [SerializeField] Transform leftArm,rightArm,leftLeg,rightLeg; bool dying; float deathTime;
        public void Die(){dying=true;deathTime=Time.time;GetComponent<Collider>().enabled=false;Destroy(gameObject,2);}
        public void Build(WorldView world,int id,int kind)
        {
            Id=id; float scale=kind==2?1.35f:kind==1?.93f:1;
            transform.localScale=Vector3.one*scale;
            var body=gameObject.AddComponent<CapsuleCollider>();body.center=new Vector3(0,1,0);body.height=2;body.radius=.42f;
            world.Box("Torn torso",new Vector3(0,1.24f,0),new Vector3(.65f,.75f,.32f),kind==2?world.Rust:world.Cloth,false,transform);
            WorldView.Shape("Head",PrimitiveType.Sphere,transform,new Vector3(0,1.87f,.08f),new Vector3(.43f,.52f,.44f),world.Skin);
            world.Box("Jaw",new Vector3(0,1.7f,.24f),new Vector3(.3f,.15f,.15f),world.Dark,false,transform);
            foreach(float side in new[]{-.12f,.12f}) world.Box("Hollow eye",new Vector3(side,1.93f,.28f),new Vector3(.09f,.07f,.035f),world.Dark,false,transform);
            leftArm=Limb(world,"Left arm",new Vector3(-.46f,1.5f,0),new Vector3(.18f,.66f,.2f),world.Skin);
            rightArm=Limb(world,"Right arm",new Vector3(.46f,1.5f,0),new Vector3(.18f,.66f,.2f),world.Skin);
            leftLeg=Limb(world,"Left leg",new Vector3(-.2f,.9f,0),new Vector3(.22f,.85f,.25f),world.Cloth);
            rightLeg=Limb(world,"Right leg",new Vector3(.2f,.9f,0),new Vector3(.22f,.85f,.25f),world.Cloth);
            Target=transform.position;
        }
        Transform Limb(WorldView world,string name,Vector3 p,Vector3 size,Material material)
        {
            var joint=new GameObject(name).transform;joint.SetParent(transform,false);joint.localPosition=p;
            world.Box(name+" mesh",new Vector3(0,-size.y/2,0),size,material,false,joint);return joint;
        }
        void Update()
        {
            if(dying){transform.rotation=Quaternion.Euler(Mathf.Min(90,(Time.time-deathTime)*150),Yaw,0);return;}
            transform.position=Vector3.Lerp(transform.position,Target,1-Mathf.Exp(-22*Time.deltaTime));
            transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,Yaw,0),1-Mathf.Exp(-20*Time.deltaTime));
            float swing=Mathf.Sin(Time.time*12+Id)*38;
            leftArm.localRotation=Quaternion.Euler(-35-swing,0,-10);rightArm.localRotation=Quaternion.Euler(-35+swing,0,10);
            leftLeg.localRotation=Quaternion.Euler(swing,0,0);rightLeg.localRotation=Quaternion.Euler(-swing,0,0);
        }
    }
}
