using UnityEngine;

namespace KartUnity.Game
{
    public sealed class SasumataModels : ScriptableObject
    {
        public GameObject pink, blue, gold;
        static SasumataModels models;
        public static GameObject ForDriver(int driver)
        {
            if (!models) models = Resources.Load<SasumataModels>("SasumataModels");
            if (!models) return null;
            return driver == 2 ? models.gold : driver == 1 || driver == 4 ? models.blue : models.pink;
        }

        public static Color Tint(int driver) => driver == 2 ? new Color(1f,.83f,.26f) :
            driver == 1 || driver == 4 ? new Color(.39f,.83f,1f) : new Color(1f,.5f,.72f);
    }
}
