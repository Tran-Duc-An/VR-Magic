using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Turns the shared soldier models into one army: its colour on the cloth and armour, its helmet on the head.</summary>
    public static class ArmyDress
    {
        /// <summary>Call right after Instantiate, while the model is still in its rest pose.</summary>
        public static void Apply(GameObject body, Color colour, GameObject hat)
        {
            var block = new MaterialPropertyBlock();
            foreach (var item in body.GetComponentsInChildren<Renderer>())
                for (int i = 0; i < item.sharedMaterials.Length; i++)
                {
                    var material = item.sharedMaterials[i];
                    if (material == null || !material.HasProperty("_BaseColor") || IsBody(material.name)) continue;
                    Color own = material.GetColor("_BaseColor");
                    // Cloth carries the army colour even when its own colour is almost black; armour and leather only take a tint.
                    bool cloth = material.name.Contains("cloth") || material.name.Contains("T_Peasant") || material.name.Contains("T_Ranger");
                    float light = cloth ? Mathf.Lerp(0.8f, 1.15f, own.maxColorComponent) : Mathf.Max(0.4f, own.maxColorComponent);
                    item.GetPropertyBlock(block, i);
                    block.SetColor("_BaseColor", Color.Lerp(own, colour * light, cloth ? 0.9f : 0.35f));
                    // These painted clothes are almost black, so a normal tint would never show. Values above one lift them.
                    if (material.name.Contains("T_Peasant") || material.name.Contains("T_Ranger")) block.SetVector("_BaseColor", (Vector4)(Color.Lerp(colour, new Color(0.42f, 0.38f, 0.33f), 0.25f).linear * 6f));
                    item.SetPropertyBlock(block, i);
                }
            var animator = body.GetComponentInChildren<Animator>();
            if (hat == null || animator == null || !animator.isHuman) return;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return;
            var worn = Object.Instantiate(hat, head.position + (body.transform.up * 0.165f + body.transform.forward * 0.022f) * body.transform.lossyScale.y, body.transform.rotation);
            worn.transform.localScale = Vector3.one * body.transform.lossyScale.y;
            worn.transform.SetParent(head, true);
        }

        /// <summary>Skin, faces, hair and eyes keep their colour.</summary>
        private static bool IsBody(string material)
            => material.Contains("Body") || material.Contains("Head") || material.Contains("Hair") || material.Contains("Eye") || material.Contains("Face")
            || material.Contains("1A1618"); // the black mask some soldiers wear; in army colour it looks like a painted face
    }
}
