using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Hover al seleccionar y click al confirmar un botón de UI.
/// </summary>
[DisallowMultipleComponent]
public sealed class UiSfxHook : MonoBehaviour, ISelectHandler, IPointerClickHandler, ISubmitHandler
{
    public void OnSelect(BaseEventData eventData)
    {
        CombatSfx.PlayUiHover();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        CombatSfx.PlayUiClick();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        CombatSfx.PlayUiClick();
    }
}
