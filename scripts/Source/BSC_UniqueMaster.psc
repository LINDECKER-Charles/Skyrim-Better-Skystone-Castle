ScriptName BSC_UniqueMaster Extends BSC_CollectionMaster
{Register at the entrance of the Deep Armory, for the whole room: the one of the Collection Hall, with the chests of the unique items.}

FormList Property Records Auto
{Every record that has a place in the room, whatever its chest: one question tells whether the player carries any, and one reading which ones.}

Form[] Function Chests()
	Return BSC_Uniques.Vaults().ToArray()
EndFunction

String[] Function Titles()
	Return BSC_MenuPages.PartTitles()
EndFunction

String Function Room()
	Return "Deep Armory"
EndFunction

Int Function Place()
	Return BSC_SortShow.DeepArmory()
EndFunction

; By section, as the room is walked through: a chest holds pieces of several of them.
String Function HowFar(Form[] akChests)
	FormList All = BSC_Uniques.Sections()
	If !All
		Return Parent.HowFar(akChests)
	EndIf
	Form[] Sections = All.ToArray()
	String Lines = ""
	Int Shown = 0
	Int Total = 0
	Int Index = 0
	While Index < Sections.Length
		BSC_SectionRegister Section = Sections[Index] as BSC_SectionRegister
		If Section
			Int[] Sum = Section.Count()
			Lines += "\n" + Section.Room() + ": " + Sum[0] + " of " + Sum[1]
			Shown += Sum[0]
			Total += Sum[1]
		EndIf
		Index += 1
	EndWhile
	Return Room() + ": " + Shown + " of " + Total + " pieces on display.\n" + Lines
EndFunction

Bool Function IsPreviewing()
	Return BSC_Uniques.IsPreviewing()
EndFunction

Function EndPreview()
	BSC_Uniques.Preview().SetValueInt(0)
EndFunction

Int Function CountCarried(Actor akPlayer, Form[] akChests)
	Return akPlayer.GetItemCount(Records)
EndFunction

; Some places of a chest are lists of records: asking for the list of the chest itself would not tell.
Bool Function Concerns(Actor akPlayer, BSC_CollectionVault akVault)
	Return True
EndFunction

; Six chests would look for each thing among their records and their groups: they only get what one of them has a place for.
Form[] Function Carried(Actor akPlayer)
	Form[] All = Records.ToArray()
	Form[] Things = akPlayer.GetContainerForms()
	Form[] Found = Utility.CreateFormArray(Things.Length)
	Int Known = 0
	Int Index = Things.Length
	While Index > 0
		Index -= 1
		If Things[Index] && All.Find(Things[Index]) >= 0
			Found[Known] = Things[Index]
			Known += 1
		EndIf
	EndWhile
	If Known == 0
		Return Found
	EndIf
	Return Utility.ResizeFormArray(Found, Known)
EndFunction
