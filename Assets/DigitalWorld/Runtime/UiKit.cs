using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace DigitalWorld.Game
{
    /// <summary>UI Toolkit の部品を短く書くための補助。見た目は Resources/DW_Style.uss。</summary>
    public static class UiKit
    {
        public static T Cls<T>(this T e, string classes) where T : VisualElement { if (!string.IsNullOrEmpty(classes)) foreach (var c in classes.Split(' ')) e.AddToClassList(c); return e; }
        public static T In<T>(this T e, VisualElement parent) where T : VisualElement { parent.Add(e); return e; }
        public static VisualElement Box(VisualElement parent, string cls = "") => new VisualElement().Cls(cls).In(parent);
        public static Label Text(VisualElement parent, string text, string cls = "") => new Label(text) { enableRichText = false }.Cls(cls).In(parent);
        public static Button Btn(VisualElement parent, string text, Action click, string cls = "")
        {
            var b = new Button { text = text, focusable = false };
            b.clicked += () => { Sfx.Play("click"); click(); };
            b.RemoveFromClassList("unity-button");
            return b.Cls("btn " + cls).In(parent);
        }
        public static ScrollView Scroll(VisualElement parent)
        {
            var s = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 90 };
            return s.Cls("scroll").In(parent);
        }
        public static TextField Input(VisualElement parent, string value, string cls = "")
        {
            var f = new TextField { value = value ?? "", isDelayed = false };
            return f.Cls("input " + cls).In(parent);
        }
        public static TextField Field(VisualElement parent, string label, string value, string cls = "")
        {
            var r = Box(parent, "field"); Text(r, label);
            return Input(r, value, cls);
        }
        /// <summary>入り切りのボタン。</summary>
        public static Button Toggle(VisualElement parent, string on, string off, bool value, Action<bool> change, string cls = "") =>
            Btn(parent, value ? on : off, () => change(!value), cls + (value ? " on" : ""));
    }
}
