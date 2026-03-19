using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlaceableSelectButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DominoSandboxBuilder builder;

    [Header("Selection")]
    [SerializeField] private string placeableId;

    [Header("Optional Visuals")]
    [SerializeField] private Image targetImage;
    [SerializeField] private TMP_Text targetText;

    private void Reset()
    {
        targetImage = GetComponent<Image>();
        targetText = GetComponentInChildren<TMP_Text>();
    }

    public void SelectThisPlaceable()
    {
        if (builder == null)
        {
            Debug.LogError("[PlaceableSelectButton] Builder referansý eksik.");
            return;
        }

        if (string.IsNullOrWhiteSpace(placeableId))
        {
            Debug.LogError("[PlaceableSelectButton] placeableId boþ.");
            return;
        }

        builder.SelectPlaceableById(placeableId);
    }

    public string GetPlaceableId()
    {
        return placeableId;
    }
}