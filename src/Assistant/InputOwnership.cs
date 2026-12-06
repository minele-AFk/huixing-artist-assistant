using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Huixing.Artist
{
    // A hidden or disabled page can remain selected after an interface or
    // scene switch. Only a genuinely editable field may own keyboard input.
    internal static class InputOwnership
    {
        internal static bool IsTextInputFocused(TMP_InputField input)
        {
            return input!=null&&input.gameObject.activeInHierarchy&&input.isActiveAndEnabled&&input.interactable&&input.isFocused;
        }

        internal static bool IsTextInputFocused(UnityEngine.UI.InputField input)
        {
            return input!=null&&input.gameObject.activeInHierarchy&&input.isActiveAndEnabled&&input.interactable&&input.isFocused;
        }

        internal static bool IsTextInputFocused(GameObject selected)
        {
            if(selected==null||!selected.activeInHierarchy)return false;
            var tmp=selected.GetComponent<TMP_InputField>();
            var legacy=selected.GetComponent<UnityEngine.UI.InputField>();
            // A page transition can leave the selected object while the
            // actual input field remains its focused child.
            return IsTextInputFocused(tmp)||IsTextInputFocused(legacy)||
                IsTextInputFocused(selected.GetComponentInChildren<TMP_InputField>())||
                IsTextInputFocused(selected.GetComponentInChildren<UnityEngine.UI.InputField>());
        }

        internal static bool IsStaleTextSelection(GameObject selected)
        {
            if(selected==null)return false;
            var tmp=selected.GetComponent<TMP_InputField>();
            var legacy=selected.GetComponent<UnityEngine.UI.InputField>();
            var childTmp=selected.GetComponentInChildren<TMP_InputField>();
            var childLegacy=selected.GetComponentInChildren<UnityEngine.UI.InputField>();
            if(tmp==null&&legacy==null&&childTmp==null&&childLegacy==null)return false;
            return !IsTextInputFocused(selected);
        }

        internal static bool RepairStaleSelection()
        {
            var system=EventSystem.current;
            if(system==null||!IsStaleTextSelection(system.currentSelectedGameObject))return false;
            system.SetSelectedGameObject(null);
            return true;
        }
    }
}
