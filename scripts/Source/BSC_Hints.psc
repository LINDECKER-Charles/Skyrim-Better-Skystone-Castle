ScriptName BSC_Hints Hidden
{What an empty place answers when the player does not carry its piece: where to look for it. Nothing here is a property of the places: they keep the value that a save first gave them.}

; BSC_HintLink, from the marker of a chest to its BSC_HintList.
Keyword Function Link() Global
	Return Game.GetFormFromFile(0x0F04A0, BSC_Hall.PluginName()) as Keyword
EndFunction

; False when nothing is known of this piece: the patch is older than the plugin.
Bool Function Tell(BSC_CollectionVault akVault, Form akItem) Global
	Message Hint = Find(akVault, akItem)
	If !Hint
		Return False
	EndIf
	Hint.Show()
	Return True
EndFunction

Message Function Find(BSC_CollectionVault akVault, Form akItem) Global
	Keyword Way = Link()
	ObjectReference Marker = akVault.GetLinkedRef()
	If !Way || !Marker
		Return None
	EndIf
	ObjectReference Holder = Marker.GetLinkedRef(Way)
	If !Holder
		Return None
	EndIf
	; New to a save made before it, it may not have its script yet.
	BSC_HintList List = Holder as BSC_HintList
	Int Tries = 5
	While !List && Tries > 0
		Utility.Wait(0.1)
		List = Holder as BSC_HintList
		Tries -= 1
	EndWhile
	Int Slot = akVault.SlotOf(akItem)
	If !List || !List.Hints || Slot < 0 || List.Hints.GetSize() <= Slot
		Return None
	EndIf
	Return List.Hints.GetAt(Slot) as Message
EndFunction

; Of a Skyshard that is still to be found, by its place on the map. BSC_SKY_MissingPlaces and BSC_SKY_Hints, in the same order, in the patch of the Skyshards.
Message Function OfShard(Form akPlace) Global
	FormList Places = Game.GetFormFromFile(0x000900, BSC_SkyshardMap.PatchName()) as FormList
	FormList Texts = Game.GetFormFromFile(0x000901, BSC_SkyshardMap.PatchName()) as FormList
	If !Places || !Texts
		Return None
	EndIf
	Int Slot = Places.Find(akPlace)
	If Slot < 0 || Texts.GetSize() <= Slot
		Return None
	EndIf
	Return Texts.GetAt(Slot) as Message
EndFunction
