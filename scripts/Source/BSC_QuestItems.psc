ScriptName BSC_QuestItems Hidden
{Tells what a quest still needs. The game does not let the player drop such an item, but RemoveItem takes it all the same: its own quests do so. Nothing here
takes anything. powerofthree's Papyrus Extender reads the very mark that the inventory of the game goes by. Without it, an item is needed as long as one of the
quests that mark it runs. Kept apart, as BSC_Glass: nothing else depends on that mod.}

; GetQuestItems is in every version from 5.3.0 on. The number of the plugin is its major version, or a packed one that is larger.
Bool Function CanTell() Global
	Return SKSE.GetPluginVersion("powerofthree's Papyrus Extender") >= 5
EndFunction

; BSC_UniqueQuestItems, and BSC_Library.Guards for the books: a FormList of quests, then the records that they mark, and so on. An empty list of quests: nobody knows which one, always needed.
FormList Function Guards() Global
	Return Game.GetFormFromFile(0x0F0053, BSC_Hall.PluginName()) as FormList
EndFunction

; What the holder carries for a quest, for IsNeeded. None when only the quests can tell.
Form[] Function HeldBy(ObjectReference akHolder) Global
	Form[] Marked
	If CanTell()
		Marked = PO3_SKSEFunctions.GetQuestItems(akHolder)
	EndIf
	Return Marked
EndFunction

; By hand, the item of a completed quest may go: some quests keep their mark for ever, as the one of the Attunement Sphere. The register does not take that decision.
Bool Function IsNeeded(Form akRecord, Form[] akHeld, Bool abByHand) Global
	; A quest that looks for it on the player without marking it: no mark tells, whoever reads them.
	If BSC_Library.Counted()
		FormList Looking = BSC_Uniques.GroupOf(BSC_Library.Counted(), akRecord)
		If Looking && IsOneRunning(Looking, abByHand)
			Return True
		EndIf
	EndIf
	If CanTell()
		Bool Marked = akHeld && akHeld.Find(akRecord) >= 0
		If !Marked || !abByHand
			Return Marked
		EndIf
	EndIf
	FormList Quests = BSC_Uniques.GroupOf(Guards(), akRecord)
	If !Quests && BSC_Library.Guards()
		Quests = BSC_Uniques.GroupOf(BSC_Library.Guards(), akRecord)
	EndIf
	If !Quests
		Return CanTell()
	EndIf
	Return Quests.GetSize() == 0 || IsOneRunning(Quests, abByHand)
EndFunction

Bool Function IsOneRunning(FormList akQuests, Bool abByHand) Global
	Int Index = akQuests.GetSize()
	While Index > 0
		Index -= 1
		Quest Marking = akQuests.GetAt(Index) as Quest
		If Marking && Marking.IsRunning() && !(abByHand && Marking.IsCompleted())
			Return True
		EndIf
	EndWhile
	Return False
EndFunction
