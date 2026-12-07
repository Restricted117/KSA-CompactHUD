using Brutal.Numerics;
using KSA;
using System.Xml;
using System.Xml.Linq;

namespace CompactHUD
{
    // Everything we persist per window. Defaults match the windows' own defaults,
    // so a missing file / missing element / corrupt file all fall back cleanly.
    internal struct WindowSettings
    {
        public float2 Position;
        public float Scale;
        public bool Vertical;    // info: vertical layout
        public bool PivotRight;  // info: horizontal pivot
        public bool PivotTop;    // info: vertical pivot

        public WindowSettings()
        {
            Position = new float2(0.5f, 0.5f);
            Scale = 1.0f;
            Vertical = false;
            PivotRight = true;
            PivotTop = true;
        }
    }

    internal class Utilities
    {
        static public string MetersToString(double meters, bool speed = false)
        {
            string metersStr = meters.ToString("N2") + " m";

            if (Math.Abs(meters) / 1e15 >= 10)
                metersStr = (meters / 1e15).ToString("N2") + " Pm";
            else if (Math.Abs(meters) / 1e12 >= 10)
                metersStr = (meters / 1e12).ToString("N2") + " Tm";
            else if (Math.Abs(meters) / 1e9 >= 10)
                metersStr = (meters / 1e9).ToString("N2") + " Gm";
            else if (Math.Abs(meters) / 1e6 >= 10)
                metersStr = (meters / 1e6).ToString("N2") + " Mm";
            else if (Math.Abs(meters) / 1e3 >= 10)
                metersStr = (meters / 1e3).ToString("N2") + " Km";

            return speed ? metersStr + "/s" : metersStr;
        }

        static public string SecondsToString(double seconds)
        {
            string secondsStr = seconds.ToString("N2") + " s";

            if ((((Math.Abs(seconds) / 3600) / 24) / 365) / 100 >= 5)
                secondsStr = ((((seconds / 3600) / 24) / 365) / 100).ToString("N2") + " cent";
            else if (((Math.Abs(seconds) / 3600) / 24) / 365 >= 5)
                secondsStr = (((seconds / 3600) / 24) / 365).ToString("N2") + " yrs";
            else if ((Math.Abs(seconds) / 3600) / 24 >= 5)
                secondsStr = ((seconds / 3600) / 24).ToString("N2") + " days";
            else if (Math.Abs(seconds) / 3600 >= 5)
                secondsStr = (seconds / 3600).ToString("N2") + " hr";
            else if (Math.Abs(seconds) / 60 >= 5)
                secondsStr = (seconds / 60).ToString("N2") + " min";

            return secondsStr;
        }

        static public string Fit(string s)
        {
            s = s.ToUpperInvariant();
            return s.Length > 16 ? s.Substring(0, 16) : s;
        }

        static public void SetFC(Vehicle vehicle, Enum value, bool toggle)
        {
            InputEvents.FlightComputerInputBuffer.Add(new InputEvents.FlightComputerInputData
            {
                Vehicle = vehicle,
                Toggle = toggle,
                EnumValue = value,
                Sound = null
            });
        }

        //window save data file path
        static private string filePath = Path.Combine((Path.GetDirectoryName(typeof(CompactHUD).Assembly.Location)), "CompactHUD.xml");

        // float.IsFinite rejects NaN *and* +/-Infinity. Math.Clamp/Math.Max do NOT:
        // every comparison against NaN is false, so NaN passes straight through them.
        static public bool IsFinite(float v) => float.IsFinite(v);
        static public bool IsFinite(float2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

        static XElement? RootOrNull()
        {
            if (!File.Exists(filePath))
                return null;

            try
            {
                return XDocument.Load(filePath).Root;
            }
            catch
            {
                return null;
            }
        }

        static XElement LoadOrCreateRoot(out XDocument doc)
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            XDocument? loaded = null;
            if (File.Exists(filePath) && new FileInfo(filePath).Length > 0)
            {
                try
                {
                    loaded = XDocument.Load(filePath);
                }
                catch (XmlException)
                {
                    loaded = null;
                }
            }

            if (loaded is null || loaded.Root is null)
            {
                var root = new XElement("Windows");
                doc = new XDocument(root);
                return root;
            }

            doc = loaded;
            return doc.Root;
        }

        static public WindowSettings LoadSettings(string name)
        {
            var settings = new WindowSettings();

            try
            {
                XElement? root = RootOrNull();
                XElement? match = root?.Elements("Window")
                    .FirstOrDefault(w => (string?)w.Element("Name") == name);

                if (match is null)
                    return settings;

                // Nullable casts: elements absent in older files fall back to the defaults.
                // Values are returned RAW (even NaN) so the caller can detect the bad
                // data and call the window's own ResetWinPos().
                settings.Position = new float2(
                    (float?)match.Element("X") ?? settings.Position.X,
                    (float?)match.Element("Y") ?? settings.Position.Y);

                settings.Scale = (float?)match.Element("Scale") ?? settings.Scale;
                settings.Vertical = (bool?)match.Element("Vertical") ?? settings.Vertical;
                settings.PivotRight = (bool?)match.Element("PivotRight") ?? settings.PivotRight;
                settings.PivotTop = (bool?)match.Element("PivotTop") ?? settings.PivotTop;
            }
            catch
            {
                settings = new WindowSettings();
            }

            return settings;
        }

        static public void SaveSettings(string name, in WindowSettings settings)
        {
            try
            {
                // Never write a poisoned rect: XLinq serialises NaN as literal "NaN",
                // which then survives every subsequent load.
                var safe = settings;

                if (!IsFinite(safe.Position))
                    safe.Position = new float2(0.5f, 0.5f);

                if (!IsFinite(safe.Scale))
                    safe.Scale = 1.0f;

                XElement root = LoadOrCreateRoot(out XDocument doc);

                XElement? existing = root.Elements("Window")
                    .FirstOrDefault(w => (string?)w.Element("Name") == name);

                if (existing is null)
                {
                    existing = new XElement("Window", new XElement("Name", name));
                    root.Add(existing);
                }

                existing.SetElementValue("X", safe.Position.X);
                existing.SetElementValue("Y", safe.Position.Y);
                existing.SetElementValue("Scale", safe.Scale);
                existing.SetElementValue("Vertical", safe.Vertical);
                existing.SetElementValue("PivotRight", safe.PivotRight);
                existing.SetElementValue("PivotTop", safe.PivotTop);

                doc.Save(filePath);
            }
            catch
            {
                Console.WriteLine("saving failed " + filePath);
            }
        }

        // Shared opacity lives on the root element, since both windows use the same values.
        static public void LoadHudStyle()
        {
            try
            {
                XElement? root = RootOrNull();

                HudStyle.panelOpacity = HudStyle.Clamp((float?)root?.Attribute("PanelOpacity") ?? 1f);
                HudStyle.buttonOpacity = HudStyle.Clamp((float?)root?.Attribute("ButtonOpacity") ?? 1f);
                HudStyle.textOpacity = HudStyle.Clamp((float?)root?.Attribute("TextOpacity") ?? 1f);
            }
            catch
            {
                HudStyle.panelOpacity = 1f;
                HudStyle.buttonOpacity = 1f;
                HudStyle.textOpacity = 1f;
            }
        }

        static public void SaveHudStyle()
        {
            try
            {
                XElement root = LoadOrCreateRoot(out XDocument doc);

                root.SetAttributeValue("PanelOpacity", HudStyle.Clamp(HudStyle.panelOpacity));
                root.SetAttributeValue("ButtonOpacity", HudStyle.Clamp(HudStyle.buttonOpacity));
                root.SetAttributeValue("TextOpacity", HudStyle.Clamp(HudStyle.textOpacity));

                doc.Save(filePath);
            }
            catch
            {
                Console.WriteLine("saving failed " + filePath);
            }
        }

        // Shared appearance settings: screws + text outline.
        static public void LoadHudAppearance()
        {
            try
            {
                XElement? root = RootOrNull();

                HudAppearance.drawScrews = (bool?)root?.Attribute("DrawScrews") ?? true;
                HudAppearance.textOutlineSize = HudAppearance.ClampOutline(
                    (int?)root?.Attribute("TextOutlineSize") ?? 1);
            }
            catch
            {
                HudAppearance.drawScrews = true;
                HudAppearance.textOutlineSize = 1;
            }
        }

        static public void SaveHudAppearance()
        {
            try
            {
                XElement root = LoadOrCreateRoot(out XDocument doc);

                root.SetAttributeValue("DrawScrews", HudAppearance.drawScrews);
                root.SetAttributeValue("TextOutlineSize", HudAppearance.ClampOutline(HudAppearance.textOutlineSize));

                // Retire the old shadow settings so they don't linger in the file.
                root.Attribute("TextShadow")?.Remove();
                root.Attribute("TextShadowOutline")?.Remove();
                root.Attribute("TextShadowOffset")?.Remove();
                root.Attribute("TextShadowAlpha")?.Remove();

                doc.Save(filePath);
            }
            catch
            {
                Console.WriteLine("saving failed " + filePath);
            }
        }
    }
}