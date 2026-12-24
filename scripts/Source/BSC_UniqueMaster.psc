ScriptName BSC_UniqueMaster Extends BSC_CollectionMaster
{Register at the entrance of the Deep Armory, for its six parts: the one of the Collection Hall, with the chests of the unique items.}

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
