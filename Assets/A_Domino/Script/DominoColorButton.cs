using UnityEngine;
using UnityEngine.UI;

public class DominoColorButton : MonoBehaviour
{
    [SerializeField] private DominoSandboxBuilder builder;
    [SerializeField] private Color buttonColor = Color.white;
    [SerializeField] private Image targetImage;

    private void Reset()
    {
        targetImage = GetComponent<Image>();
    }

    private void Start()
    {
        if (targetImage != null)
            targetImage.color = buttonColor;
    }

    public void ApplyColor()
    {
        if (builder == null)
        {
            Debug.LogError("[DominoColorButton] Builder referansý eksik.");
            return;
        }

        builder.SetDominoColor(buttonColor);
    }

    public void SetButtonColor(Color newColor)
    {
        buttonColor = newColor;

        if (targetImage != null)
            targetImage.color = buttonColor;
    }
}