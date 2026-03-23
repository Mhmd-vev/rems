using UnityEngine;
using TMPro;
using StarterAssets;

public class TreeCounterUI : MonoBehaviour
{
    public ThirdPersonController controllerA;
    public ThirdPersonController controllerB;
    public TextMeshProUGUI counterText;
    public string prefix = "Arbres total : ";

    private void Update()
    {
        if (counterText == null) return;

        int a = controllerA != null ? controllerA.TreesDestroyed : 0;
        int b = controllerB != null ? controllerB.TreesDestroyed : 0;
        counterText.text = prefix + (a + b);
    }
}
