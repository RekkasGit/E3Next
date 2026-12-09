using E3Core.Processors;
using E3Core.Utility;
using IniParser;
using IniParser.Model;
using MonoCore;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace E3Core.Settings
{
    public class AdvSettingInvokeAttribute : Attribute
    {
    }
    public class ClassInvokeAttribute : Attribute
    {
        private Data.Class _currentClass;

        public Data.Class CurrentClass
        {
            get { return _currentClass; }
            set { _currentClass = value; }
        }


        public ClassInvokeAttribute(Data.Class classType)
        {
            _currentClass = classType;
        }

    }
    public class AdvancedSettings : BaseSettings
    {

        //  public static Dictionary<string, Action> _methodLookup = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);

        public static Dictionary<string, Action> MethodLookup = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        public static ConcurrentDictionary<string,Action> ClassMethodLookup = new ConcurrentDictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, List<string>> ClassMethodsAsStrings = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private string filename = string.Empty;
        public AdvancedSettings()
        {

            Reset();
            LoadData();
        
        }
        public void Reset()
        {
            MethodLookup.Clear();
            ClassMethodLookup.Clear();
            ClassMethodsAsStrings.Clear();
        }
        public void LoadData()
        {
            InitMethods();
            filename = GetSettingsFilePath("Advanced Settings.ini");
            if (!String.IsNullOrEmpty(CurrentSet))
            {
                filename = filename.Replace(".ini", "_" + CurrentSet + ".ini");
            }
            IniData parsedData;

            FileIniDataParser fileIniData = e3util.CreateIniParser();

            if (!System.IO.File.Exists(filename))
            {
                if (!System.IO.Directory.Exists(_configFolder + _settingsFolder))
                {
                    System.IO.Directory.CreateDirectory(_configFolder + _settingsFolder);
                }
                _log.Write($"Creating new Adv settings:{filename}");
                CreateSettings();
            }
            parsedData = fileIniData.ReadFile(filename);


            foreach (var shortname in Data.EQClasses.ClassShortNames)
            {
                ClassMethodsAsStrings.Add(shortname, new List<string>());
                LoadKeyData($"{shortname} Functions", $"{shortname} Function", parsedData, ClassMethodsAsStrings[shortname]);
            }
         
        }
        public void InitMethods()
        {

            MethodLookup.Clear();
            ClassMethodLookup.Clear();
			ClassMethodsAsStrings.Clear();
			//var method = typeof(AdvancedSettings).GetMethod("check_summonitems");
			//var func = (Action)method.CreateDelegate(typeof(Action), this);

			//find all methods in all classes that have the adv setting invoke attribute. 
			var methods = AppDomain.CurrentDomain.GetAssemblies() 
            .SelectMany(x => x.GetTypes()) 
            .Where(x => x.IsClass)
            .SelectMany(x => x.GetMethods()) 
            .Where(x => x.GetCustomAttributes(typeof(AdvSettingInvokeAttribute), false).FirstOrDefault() != null); // returns only methods that have the InvokeAttribute

            foreach (var foundMethod in methods) // iterate through all found methods
            {
                //these are static don't need to create an instance
                var func = (Action)foundMethod.CreateDelegate(typeof(Action));
                MethodLookup.Add(foundMethod.Name, func);
                
            }
            methods = AppDomain.CurrentDomain.GetAssemblies()
           .SelectMany(x => x.GetTypes())
           .Where(x => x.IsClass)
           .SelectMany(x => x.GetMethods())
           .Where(x => x.GetCustomAttributes(typeof(ClassInvokeAttribute),false).FirstOrDefault() != null); // returns only methods that have the InvokeAttribute

            foreach (var foundMethod in methods) // iterate through all found methods
            {
                //if the attribute class is the same as our current class.
                Data.Class configClass = ((ClassInvokeAttribute)foundMethod.GetCustomAttribute(typeof(ClassInvokeAttribute), false)).CurrentClass;
                if ((E3.CurrentClass &configClass) == E3.CurrentClass)
                { 
                    //these are static don't need to create an instance
                    var func = (Action)foundMethod.CreateDelegate(typeof(Action));
                    ClassMethodLookup.TryAdd(foundMethod.Name, func);
                }
            }

           
        }
        public  void CreateSettings()
        {
    
            if (!System.IO.File.Exists(filename) && !System.IO.File.Exists(filename))
            {
                if (!System.IO.Directory.Exists(_configFolder+_settingsFolder))
                {   
                    System.IO.Directory.CreateDirectory(_configFolder+ _settingsFolder);
                }
                //file straight up doesn't exist, lets create it
                System.IO.File.WriteAllText(filename, filePayload);

            }

        }

       
      

       
        string filePayload =
	   @"
[WAR Functions]
WAR Function=check_Burns
WAR Function=check_CombatBuffs
WAR Function=check_Nukes
WAR Function=check_Buffs
[BRD Functions]
BRD Function=check_Burns
BRD Function=check_Debuffs
BRD Function=check_Buffs
BRD Function=check_Nukes
[BST Functions]
BST Function=check_Burns
BST Function=check_Debuffs
BST Function=check_Heals
BST Function=check_OffAssistSpells
BST Function=check_Cures
BST Function=check_Buffs
BST Function=check_Nukes
BST Function=check_Pets
BST Function=check_DoTs
[BER Functions]
BER Function=check_Burns
BER Function=check_Nukes
BER Function=check_Buffs
[CLR Functions]
CLR Function=check_Cures
CLR Function=check_CombatBuffs
CLR Function=Check_Stuns
CLR Function=check_Burns
CLR Function=check_AE
CLR Function=check_Nukes
CLR Function=check_Buffs
CLR Function=check_Debuffs
CLR Function=check_Pets
[DRU Functions]
DRU Function=check_Burns
DRU Function=check_CombatBuffs
DRU Function=check_Debuffs
DRU Function=Check_Stuns
DRU Function=check_Cures
DRU Function=check_Buffs
DRU Function=check_DoTs
DRU Function=check_OffAssistSpells
DRU Function=check_AE
DRU Function=check_Nukes
DRU Function=check_Pets
[ENC Functions]
ENC Function=check_Heals
ENC Function=check_Charm
ENC Function=check_OffAssistSpells
ENC Function=check_Burns
ENC Function=check_Debuffs
ENC Function=Check_Stuns
ENC Function=check_CombatBuffs
ENC Function=check_DoTs
ENC Function=check_Nukes
ENC Function=check_Buffs
ENC Function=check_AE
ENC Function=check_Pets
[MAG Functions]
MAG Function=check_Heals
MAG Function=check_Burns
MAG Function=check_CombatBuffs
MAG Function=check_Pets
MAG Function=check_Debuffs
MAG Function=check_Nukes
MAG Function=check_Ae
MAG Function=check_Buffs
[MNK Functions]
MNK Function=check_Burns
MNK Function=check_CombatBuffs
MNK Function=check_Nukes
MNK Function=check_Buffs
[NEC Functions]
NEC2 Function=check_NecroAggro
NEC Function=check_Heals
NEC Function=check_CombatBuffs
NEC Function=check_Pets
NEC Function=check_Burns
NEC Function=check_Debuffs
NEC Function=check_DoTs
NEC Function=check_OffAssistSpells
NEC Function=check_Buffs
NEC Function=check_Nukes
[PAL Functions]
PAL Function=check_Stuns
PAL Function=check_CombatBuffs
PAL Function=check_Burns
PAL Function=check_Heals
PAL Function=check_Cures
PAL Function=check_Buffs
PAL Function=check_Nukes
[RNG Functions]
RNG Function=check_RangerAggro
RNG Function=check_Burns
RNG Function=check_CombatBuffs
RNG Function=check_Heals
RNG Function=check_DoTs
RNG Function=check_Debuffs
RNG Function=check_Nukes
RNG Function=check_Buffs
[ROG Functions]
ROG Function=check_Burns
ROG Function=check_Nukes
ROG Function=check_Buffs
[SHD Functions]
SHD Function=check_AE
SHD Function=check_Burns
SHD Function=check_CombatBuffs
SHD Function=Check_Stuns
SHD Function=check_Heals
SHD Function=check_Debuffs
SHD Function=check_DoTs
SHD Function=check_Nukes
SHD Function=check_Buffs
SHD Function=check_Pets
[SHM Functions]
SHM Function=check_MalosTotem
SHM Function=check_Burns
SHM Function=check_CombatBuffs
SHM Function=check_Debuffs
SHM Function=Check_Stuns
SHM Function=check_Cures
SHM Function=check_Buffs
SHM Function=check_DoTs
SHM Function=check_OffAssistSpells
SHM Function=check_Nukes
SHM Function=check_Pets
[WIZ Functions]
WIZ Function=check_Burns
WIZ Function=check_Heals
WIZ Function=check_CombatBuffs
WIZ Function=check_Buffs
WIZ Function=check_AE
WIZ Function=check_Nukes
";

    }
}
