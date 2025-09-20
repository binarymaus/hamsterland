using UnityEngine;

namespace Assets
{
    public class Game : MonoBehaviour
    {
        public GameObject[] doodads;

        public Transform doodadParent;

        public int count = 100;

        public float range = 1000f;

        void Start()
        {
            for(var i = 0; i < count; i++)
            {
                var position = new Vector3(
                    Random.Range(-range, range),
                    0,
                    Random.Range(-range, range)
                );
                var doodad = doodads[Random.Range(0, doodads.Length)];
                var gameObject = Instantiate(doodad);
                gameObject.transform.position = position;
                gameObject.transform.rotation = Quaternion.Euler(gameObject.transform.rotation.eulerAngles.x, Random.Range(0, 360), gameObject.transform.rotation.eulerAngles.z);
                gameObject.transform.SetParent(doodadParent, true);
            }
        }
    }
}