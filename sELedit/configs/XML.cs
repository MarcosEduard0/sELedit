using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;
using System.IO;
using System.Diagnostics;

namespace sELedit.configs
{
    // using System.Xml.Serialization;
    // XmlSerializer serializer = new XmlSerializer(typeof(Root));
    // using (StringReader reader = new StringReader(xml))
    // {
    //    var test = (Root)serializer.Deserialize(reader);
    // }

    [XmlRoot(ElementName = "Settings")]
    public class Settings
    {
        public static Settings Load(string path, out bool loaded)
        {
            loaded = false;
            try
            {
                if (File.Exists(path))
                {
                    using (var reader = new StreamReader(path))
                    {
                        var settings = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(reader);
                        if (settings != null)
                        {
                            loaded = true;
                            return settings;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                Trace.WriteLine("Nao foi possivel ler Settings.xml: " + ex);
            }
            return new Settings();
        }

        [XmlElement(ElementName = "Version")]
        public string Version { get; set; }

        [XmlElement(ElementName = "ElementsDataPath")]
        public string ElementsDataPath { get; set; }

        [XmlElement(ElementName = "TasksDataPath")]
        public string TasksDataPath { get; set; }

        [XmlElement(ElementName = "SurfacesPckPath")]
        public string SurfacesPckPath { get; set; }

        [XmlElement(ElementName = "ConfigsPckPath")]
        public string ConfigsPckPath { get; set; }

		[XmlElement(ElementName = "GshopDataPath")]
		public string GshopDataPath { get; set; }

		[XmlElement(ElementName = "Gshop1DataPath")]
		public string Gshop1DataPath { get; set; }

		[XmlElement(ElementName = "Language")]
        public int Language { get; set; }
    }

   
}
