using E3Core.Utility;
using IniParser.Model;
using IniParser;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using E3Core.Processors;
using MonoCore;

namespace E3Core.Settings.FeatureSettings
{
    public class TributeDataFile : BaseSettings
    {
        private Dictionary<string, bool> _tributeData;

        public TributeDataFile()
        {
            RegisterEvents();
        }

        private void RegisterEvents()
        {
            EventProcessor.RegisterCommand("/tribute", x =>
            {
                if (x.args.Count == 0)
                {
                    return;
                }

                var useTribute = string.Equals(x.args[0], "On", StringComparison.OrdinalIgnoreCase);
                SaveData(Zoning.CurrentZone.ShortName, useTribute);
                ToggleTribute();
            });

			EventProcessor.RegisterCommand("/e3tribute-list", x =>
			{
              
                if(x.args.Count==0)
                {
                    E3.Bots.BroadcastCommandToGroup("/e3tribute-list me",x);
                }
               
				Int32 currentFavor = MQ.Query<Int32>("${Me.CurrentFavor}");
				E3.Bots.Broadcast($"\agTotal Tribute:{currentFavor:n0}");

			},"Lists out current favor");
		}

        public void LoadData()
        {
            string fileName = GetSettingsFilePath("Tribute Settings.ini");
            CreateIfMissing(fileName);
            FileIniDataParser fileIniData = e3util.CreateIniParser();
            var parsedData = fileIniData.ReadFile(fileName);
            _tributeData = parsedData.Sections.SelectMany(s => s.Keys).Where(w => !w.KeyName.Contains("is for"))
                .ToDictionary(k => k.KeyName, v => string.Equals(v.Value, "On", StringComparison.OrdinalIgnoreCase));
            _fileLastModifiedFileName = fileName;
            _fileLastModified = System.IO.File.GetLastWriteTime(fileName);
        }

        //A fresh config folder has no Tribute Settings.ini. Start it empty: every zone is Off
        //until it is first seen, and ToggleTribute saves it then.
        private void CreateIfMissing(string fileName)
        {
            if (System.IO.File.Exists(fileName)) return;
            if (!System.IO.Directory.Exists(_configFolder + _settingsFolder))
            {
                System.IO.Directory.CreateDirectory(_configFolder + _settingsFolder);
            }
            _log.Write($"Creating new tribute data file:{fileName}");
            System.IO.File.WriteAllText(fileName, string.Empty);
        }

        public void ToggleTribute()
        {
            var tributeActive = MQ.Query<bool>("${Me.TributeActive}");
            if (_tributeData.TryGetValue(Zoning.CurrentZone.ShortName, out var useTribute))
            {
                if (useTribute && !tributeActive)
                {
                    if (MQ.Query<int>("${Me.CurrentFavor}") > 500)
                    {
                        SetTribute();
                    }
                    else
                    {
                        E3.Bots.Broadcast($"\arTribute is on for {Zoning.CurrentZone.Name}, but i don't have enough favor to turn it on :(");
                    }
                }
                else if (!useTribute && tributeActive)
                {
                    SetTribute();
                }
            }
            else
            {
                SaveData(Zoning.CurrentZone.ShortName, false);
            }
        }

        private void SetTribute()
        {
            MQ.Cmd("/keypress TOGGLE_TRIBUTEBENEFITWIN");
            MQ.Cmd("/notify TBW_PersonalPage TBWP_ActivateButton leftmouseup");
            MQ.Cmd("/keypress TOGGLE_TRIBUTEBENEFITWIN");
            var tributeActive = MQ.Query<bool>("${Me.TributeActive}");
            if (tributeActive)
            {
                MQ.Cmd("/echo I've entered a tribute zone; turning tribute on");
            }
            else
            {
                MQ.Cmd("/echo Not a tribute zone; turning tribute off");
            }
        }

        public void SaveData(string zoneName, bool useTribute)
        {
            string fileName = GetSettingsFilePath("Tribute Settings.ini");
            CreateIfMissing(fileName);
            FileIniDataParser fileIniData = e3util.CreateIniParser();
            fileIniData.Parser.Configuration.AllowDuplicateKeys = false;
            fileIniData.Parser.Configuration.OverrideDuplicateKeys = false;
            var parsedData = fileIniData.ReadFile(fileName);
            var section = parsedData.Sections.GetSectionData(zoneName.Substring(0, 1));
            if (section != null)
            {
                section.Keys.RemoveKey(zoneName);
                section.Keys.AddKey(zoneName, useTribute ? "On" : "Off");
            }
            else
            {
                parsedData.Sections.AddSection(zoneName.Substring(0, 1));
                parsedData.Sections[zoneName.Substring(0, 1)].AddKey(zoneName, useTribute ? "On" : "Off");
            }

            //save may fail if multiple toons try and write it out at the same time. this is why shared settings suck
            try
            {
				fileIniData.WriteFile(fileName, parsedData);
			}
            catch(Exception)
            {
                MQ.Delay(500);
            }
            LoadData();
        }
    }
}
