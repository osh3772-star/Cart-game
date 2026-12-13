using UnityEngine;

namespace KartUnity.Courses
{
    // Attach once to the source camera. Local split cameras clone the settings.
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(Camera))]
    public sealed class TourLens:MonoBehaviour
    {
        public Shader shader;
        public Color low,high;
        public int number;
        [System.NonSerialized] public float immersion;
        [System.NonSerialized] public float treasureAge;
        int keys;
        TourStage tour;
        Material finish;

        void OnEnable() => GetComponent<Camera>().depthTextureMode|=DepthTextureMode.Depth;

        void OnPreCull()
        {
            if(tour && number==3) tour.PoseTreasure(treasureAge,keys);
        }

        public void SetTreasure(TourStage stage,float age,int found=0)
        {
            tour=stage;
            keys=found;
            treasureAge=age;
        }

        public static void Attach(Camera camera,TourStage stage)
        {
            if(!stage || !camera) return;
            if(!camera.TryGetComponent<TourLens>(out var lens))
                lens=camera.gameObject.AddComponent<TourLens>();
            camera.depthTextureMode|=DepthTextureMode.Depth;
            lens.SetTreasure(stage,0);
            lens.shader=stage.grade;
            lens.low=stage.bounce;
            lens.high=stage.skylight;
            lens.number=stage.number;
        }

        void OnDisable()
        {
            if(!finish) return;
            if(Application.isPlaying) Destroy(finish);
            else DestroyImmediate(finish);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if(!shader || !shader.isSupported) { Graphics.Blit(src,dst); return; }
            if(!finish) finish=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            int w=Mathf.Max(2,src.width/4),h=Mathf.Max(2,src.height/4);
            var a=RenderTexture.GetTemporary(w,h,0,src.format);
            var b=RenderTexture.GetTemporary(w,h,0,src.format);
            try
            {
                a.filterMode=b.filterMode=FilterMode.Bilinear;
                finish.SetColor("_Bounce",low);
                finish.SetColor("_Sky",high);
                finish.SetFloat("_Stage",number);
                finish.SetFloat("_Dive",immersion);
                Graphics.Blit(src,a,finish,0);
                finish.SetVector("_Step",new Vector4(1f/w,0));
                Graphics.Blit(a,b,finish,1);
                finish.SetVector("_Step",new Vector4(0,1f/h));
                Graphics.Blit(b,a,finish,1);
                finish.SetTexture("_Bloom",a);
                Graphics.Blit(src,dst,finish,2);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(a);
                RenderTexture.ReleaseTemporary(b);
            }
        }
    }
}
