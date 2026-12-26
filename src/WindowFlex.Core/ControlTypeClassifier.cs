namespace WindowFlex.Core;

public static class ControlTypeClassifier
{
    public static bool Classify(string programmaticTypeName, bool isKeyboardFocusable, bool hasInvokePattern, AppProfile profile)
    {
        string type = programmaticTypeName.StartsWith("ControlType.", StringComparison.Ordinal) ? programmaticTypeName[12..] : programmaticTypeName;
        if (isKeyboardFocusable && type is not ("List" or "Tree" or "Window" or "Pane" or "TitleBar")) return false;
        if (type is "List" or "Tree") return profile.AllowBlankListArea;
        // The element at the point being the window itself means no child control sits there.
        // Title bars in XAML shells report as focusable, and their buttons are separate Button elements.
        if (type is "Window" or "TitleBar") return !hasInvokePattern;
        // A focusable Pane is usually a custom-drawn surface, such as an editor or canvas.
        return type is "Pane" or "ToolBar" or "StatusBar" or "Group" or "Separator" or "Custom"
            && !isKeyboardFocusable && !hasInvokePattern;
    }
}
