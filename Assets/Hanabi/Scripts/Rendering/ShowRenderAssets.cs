using UnityEngine;

namespace Hanabi.Rendering
{
    [CreateAssetMenu(menuName = "Hanabi/Show Render Assets")]
    public sealed class ShowRenderAssets : ScriptableObject
    {
        public Shader fire, landscape;
        public Texture2D hills, shore, shore_lights, bank, reeds_left, reeds_right;
        public Texture2D figure_body, figure_head, figure_arm, props, duck;

        internal void Apply(Material material)
        {
            material.SetTexture("_Hills", hills);
            material.SetTexture("_Shore", shore);
            material.SetTexture("_ShoreLights", shore_lights);
            material.SetTexture("_Bank", bank);
            material.SetTexture("_ReedsLeft", reeds_left);
            material.SetTexture("_ReedsRight", reeds_right);
            material.SetTexture("_Body", figure_body);
            material.SetTexture("_Head", figure_head);
            material.SetTexture("_Arm", figure_arm);
            material.SetTexture("_Props", props);
            material.SetTexture("_Duck", duck);
        }
    }
}
