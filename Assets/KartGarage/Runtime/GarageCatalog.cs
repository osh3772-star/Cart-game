using UnityEngine;
namespace KartUnity.Garage
{
    [CreateAssetMenu(menuName="Kart Garage/Vehicle catalog")]
    public class GarageCatalog : ScriptableObject
    {
        public GameObject[] vehicles;
        public GameObject[] drivers;
        public GarageRig Spawn(int driver, int vehicle, Transform mount){
            int driverCount=drivers!=null&&drivers.Length>=17?5:4;
            if(driver<0||driver>=driverCount||vehicle<0||vehicle>=vehicles.Length)throw new System.ArgumentOutOfRangeException();
            var root=new GameObject("Garage • "+vehicles[vehicle].name+" / "+(driver+1));
            root.transform.SetParent(mount,false);
            var rig=root.AddComponent<GarageRig>();
            rig.geometry=new GameObject("Lean").transform;rig.geometry.SetParent(root.transform,false);
            rig.body=Instantiate(vehicles[vehicle],rig.geometry,false);
            int posture=vehicle==3?1:vehicle==4?2:0;
            // The high rear decks need side-swept tails on the second and fourth pilots.
            bool raisedDeck=vehicle==6||vehicle==7||vehicle==8;
            int pilotIndex=driver==4?14+posture:posture*4+driver;
            if(raisedDeck&&driver==1)pilotIndex=12;
            if(raisedDeck&&driver==3)pilotIndex=13;
            rig.pilot=Instantiate(drivers[pilotIndex],rig.geometry,false);
            if(vehicle==8)rig.pilot.transform.localPosition+=new Vector3(0,.128f,.075f);
            else if(raisedDeck)rig.pilot.transform.localPosition+=new Vector3(0,.019f,.033f);
            if(vehicle==5)rig.pilot.transform.localPosition+=new Vector3(0,.155f,.082f);
            rig.Bind(driver,vehicle);
            return rig;
        }
    }
}
