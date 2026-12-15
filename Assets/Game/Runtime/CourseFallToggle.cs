using KartUnity.Courses;
using UnityEngine;

namespace KartUnity.Game
{
    // Shared by the course drawer and the local/online course picker.
    public static class CourseFallToggle
    {
        public static bool Pressed => Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.JoystickButton8);

        public static bool Draw(Rect bounds, string course, bool on, bool editable, bool compact = false)
        {
            int count = CourseDrop.For(course).Length;
            if (count == 0) return false;

            bool hover = editable && bounds.Contains(Event.current.mousePosition);
            var fill = on ? GameUi.SunSoft : GameUi.Sky;
            GameUi.Fill(bounds,fill,14);
            GameUi.Outline(bounds,hover ? GameUi.Ink : GameUi.Cocoa,hover ? 2.5f : 1.6f,14);
            string title = GameLoc.T("추락","落下");
            string key = editable ? "G / L3" : GameLoc.T("방장 설정","ホスト設定");
            if (compact)
            {
                GameUi.Text(new Rect(bounds.x+9,bounds.y,42,bounds.height),title,14,GameUi.Ink,true,TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(bounds.x+53,bounds.y,bounds.width-125,bounds.height),key,11,GameUi.Ink,true,TextAnchor.MiddleCenter);
            }
            else
            {
                GameUi.Text(new Rect(bounds.x,bounds.y+4,bounds.width,25),
                    GameLoc.T($"추락  ·  {count}구간",$"落下  ·  {count}か所"),15,GameUi.Ink,true,TextAnchor.MiddleCenter);
                GameUi.Text(new Rect(bounds.x,bounds.yMax-28,bounds.width,24),key,12,GameUi.Ink,true,TextAnchor.MiddleCenter);
            }

            // The label and knob both convey the state without relying on hue.
            float w = compact ? 64 : 84;
            float h = compact ? 24 : 28;
            var track = new Rect(compact ? bounds.xMax-w-8 : bounds.center.x-w*.5f,bounds.center.y-h*.5f,w,h);
            GameUi.Fill(track,GameUi.Cocoa,h*.5f);
            float x = on ? track.xMax-h+3 : track.x+3;
            GameUi.Fill(new Rect(x,track.y+3,h-6,h-6),on ? GameUi.Sun : GameUi.Cream,h*.5f);
            GameUi.Text(new Rect(track.x+(on ? 1 : h-2),track.y,w-h+1,h),on ? "ON" : "OFF",
                compact ? 12 : 14,GameUi.Cream,true,TextAnchor.MiddleCenter);
            return editable && GUI.Button(bounds,GUIContent.none,GUIStyle.none);
        }
    }
}
