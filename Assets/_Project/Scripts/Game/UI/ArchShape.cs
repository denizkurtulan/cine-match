using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// Gives an Image the stage-arch shape (a round top on straight sides) at run time; the scene cannot store the
    /// drawn shape. Used for the director's frame, its rim and the window he stands in.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class ArchShape : MonoBehaviour
    {
        private void Awake()
        {
            var img = GetComponent<Image>();
            img.sprite = PlaceholderArt.Arch();
            img.type = Image.Type.Simple;
        }
    }
}
