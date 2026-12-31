ScriptName BSC_SortChest Extends ObjectReference
{Sorting cart of the crafting wing: once it is closed, everything inside goes to the container that keeps that kind of item.
A rule is one index shared by the four Rule arrays. Rules of the same form type are contiguous and the first match wins,
so a new container only needs data in the plugin. Requires SKSE.}

Int[] Property RuleTypes Auto
{Form type the rule applies to, as returned by Form.GetType.}
Int[] Property RuleTraits Auto
{Trait the item must have, or -1 for any. The meaning depends on the form type: see GetTrait.}
Form[] Property RuleFilters Auto
{Keyword the item must have, FormList that must contain it, or None.}
ObjectReference[] Property RuleBins Auto
{Container that receives the item.}
ObjectReference Property OtherBin Auto
{Container that receives whatever no rule matches.}

String[] Property Schools Auto
{Magic schools by actor value name. The trait of a spell tome is its position here, counted from 1.}
Keyword[] Property RestoreKeywords Auto
{Magic effect keywords of the health, magicka and stamina potions, in that order.}
SoundDescriptor Property DrinkSound Auto
{Food that makes this sound when consumed is a drink.}
Bool Property InspectGear = True Auto
{Look for enchantments made by the player on gear whose base item has none. Slower: each piece is handled on its own.}

Message Property SortedMessage Auto
Message Property UnsortedMessage Auto

Int Property TypeArmor = 26 AutoReadOnly Hidden
Int Property TypeBook = 27 AutoReadOnly Hidden
Int Property TypeWeapon = 41 AutoReadOnly Hidden
Int Property TypePotion = 46 AutoReadOnly Hidden

Int Property TraitNone = 0 AutoReadOnly Hidden
Int Property TraitEnchanted = 1 AutoReadOnly Hidden
Int Property TraitFood = 1 AutoReadOnly Hidden
Int Property TraitDrink = 2 AutoReadOnly Hidden
Int Property TraitPoison = 3 AutoReadOnly Hidden
Int Property TraitRestore = 4 AutoReadOnly Hidden

; Up to 1.0.1 the gear the cart stored belonged to the cart, which made it stolen: true once the bins have their gear back.
Bool Cleaned

Event OnLoad()
	; A save made while sorting must not leave the cart locked.
	BlockActivation(False)
	GoToState("Ready")
	If !Cleaned
		GoToState("Sorting")
		BlockActivation(True)
		CleanBins()
		BlockActivation(False)
		GoToState("Ready")
	EndIf
EndEvent

Auto State Ready
	Event OnActivate(ObjectReference akActionRef)
		If akActionRef != Game.GetPlayer()
			Return
		EndIf

		GoToState("Sorting")
		WaitUntilClosed()
		BlockActivation(True)
		If GetNumItems() > 0
			BSC_SortShow.Play(BSC_SortShow.Cart())
		EndIf
		Int Moved = StoreAll(Self)
		BSC_SortShow.End(BSC_SortShow.Cart())
		BlockActivation(False)
		Report(Moved)
		GoToState("Ready")
	EndEvent
EndState

State Sorting
	Event OnActivate(ObjectReference akActionRef)
	EndEvent
EndState

Function WaitUntilClosed()
	; Wait does not elapse while a menu pauses the game. The loop covers mods that keep the game running in menus.
	Utility.Wait(0.5)
	While UI.IsMenuOpen("ContainerMenu")
		Utility.Wait(0.5)
	EndWhile
EndFunction

Function Report(Int aiMoved)
	If GetNumItems() > 0
		UnsortedMessage.Show(aiMoved)
	ElseIf aiMoved > 0
		SortedMessage.Show(aiMoved)
	EndIf
EndFunction

Int Function StoreAll(ObjectReference akSource)
{Stores every item of akSource. Returns the number of items moved.}
	Int Moved = 0
	Int Index = akSource.GetNumItems()
	While Index > 0
		; The show ends by itself after a while: a large heap asks for it again as it goes.
		If Index % 40 == 0
			BSC_SortShow.Play(BSC_SortShow.Cart())
		EndIf
		Index -= 1
		Form Item = akSource.GetNthForm(Index)
		If Item
			Moved += Store(Item, akSource)
		EndIf
	EndWhile
	Return Moved
EndFunction

Int Function Store(Form akItem, ObjectReference akSource)
{Moves every akItem of akSource to its container. Returns the number of items moved.}
	Int Count = akSource.GetItemCount(akItem)
	If Count <= 0
		Return 0
	EndIf

	Int Type = akItem.GetType()
	Int Trait = GetTrait(akItem, Type)
	If InspectGear && Trait == TraitNone && (Type == TypeArmor || Type == TypeWeapon)
		StoreGear(akItem, Type, Count, akSource)
	Else
		akSource.RemoveItem(akItem, Count, True, FindBin(akItem, Type, Trait))
	EndIf
	Return Count
EndFunction

Function StoreGear(Form akItem, Int aiType, Int aiCount, ObjectReference akSource)
	Hand(akItem, aiCount, akSource, FindBin(akItem, aiType, TraitNone), FindBin(akItem, aiType, TraitEnchanted))
EndFunction

Function Hand(Form akItem, Int aiCount, ObjectReference akSource, ObjectReference akPlainBin, ObjectReference akEnchantedBin)
{Gear enchanted by the player shares its base item with plain gear: only a reference of the piece tells them apart.}
	Int Left = aiCount
	While Left > 0
		ObjectReference Piece = akSource.DropObject(akItem, 1)
		If !Piece
			akSource.RemoveItem(akItem, Left, True, akPlainBin)
			Return
		EndIf

		Disown(Piece)
		If Piece.GetEnchantment()
			akEnchantedBin.AddItem(Piece, 1, True)
		Else
			akPlainBin.AddItem(Piece, 1, True)
		EndIf
		Left -= 1
	EndWhile
EndFunction

Function Disown(ObjectReference akPiece)
{A container owns what it drops, and so the piece would be stolen once stored: it goes back to nobody, as it was inside. A piece that a person or a faction
owns stays theirs.}
	If !akPiece.GetActorOwner() && !akPiece.GetFactionOwner()
		akPiece.SetActorOwner(None)
	EndIf
EndFunction

Function CleanBins()
{Gives back to nobody the gear that the cart owned up to 1.0.1, in the bins where it is, and only once.}
	Int Index = RuleBins.Length
	While Index > 0
		Index -= 1
		If (RuleTypes[Index] == TypeArmor || RuleTypes[Index] == TypeWeapon) && RuleBins.Find(RuleBins[Index]) == Index
			CleanBin(RuleBins[Index])
		EndIf
	EndWhile
	If RuleBins.Find(OtherBin) < 0
		CleanBin(OtherBin)
	EndIf
	Cleaned = True
EndFunction

Function CleanBin(ObjectReference akBin)
	Int Index = akBin.GetNumItems()
	While Index > 0
		Index -= 1
		Form Item = akBin.GetNthForm(Index)
		; What the cart still holds would mix with the pieces of the bin.
		If Item && (Item.GetType() == TypeArmor || Item.GetType() == TypeWeapon) && GetItemCount(Item) == 0
			Int Count = akBin.GetItemCount(Item)
			; Through the cart and back: the piece of a bin is only told apart once dropped.
			akBin.RemoveItem(Item, Count, True, Self)
			Hand(Item, Count, Self, akBin, akBin)
		EndIf
	EndWhile
EndFunction

ObjectReference Function FindBin(Form akItem, Int aiType, Int aiTrait)
{Returns the container of the first rule that matches.}
	Int Index = RuleTypes.Find(aiType)
	While Index >= 0 && Index < RuleTypes.Length && RuleTypes[Index] == aiType
		If (RuleTraits[Index] == -1 || RuleTraits[Index] == aiTrait) && Passes(akItem, RuleFilters[Index])
			Return RuleBins[Index]
		EndIf
		Index += 1
	EndWhile
	Return OtherBin
EndFunction

Bool Function Passes(Form akItem, Form akFilter)
	If !akFilter
		Return True
	EndIf

	Keyword Tag = akFilter as Keyword
	If Tag
		Return akItem.HasKeyword(Tag)
	EndIf
	Return (akFilter as FormList).HasForm(akItem)
EndFunction

Int Function GetTrait(Form akItem, Int aiType)
{What keywords do not say: enchanted gear, school of a spell tome, kind of potion.}
	If aiType == TypeWeapon
		Return GetGearTrait((akItem as Weapon).GetEnchantment())
	ElseIf aiType == TypeArmor
		Return GetGearTrait((akItem as Armor).GetEnchantment())
	ElseIf aiType == TypeBook
		Return GetSchoolTrait((akItem as Book).GetSpell())
	ElseIf aiType == TypePotion
		Return GetPotionTrait(akItem as Potion)
	EndIf
	Return TraitNone
EndFunction

Int Function GetGearTrait(Enchantment akEnchantment)
	If akEnchantment
		Return TraitEnchanted
	EndIf
	Return TraitNone
EndFunction

Int Function GetSchoolTrait(Spell akSpell)
	If !akSpell
		Return TraitNone
	EndIf

	MagicEffect Main = akSpell.GetNthEffectMagicEffect(akSpell.GetCostliestEffectIndex())
	If !Main
		Return TraitNone
	EndIf
	Return Schools.Find(Main.GetAssociatedSkill()) + 1
EndFunction

Int Function GetPotionTrait(Potion akPotion)
	If akPotion.IsFood()
		If akPotion.GetUseSound() == DrinkSound
			Return TraitDrink
		EndIf
		Return TraitFood
	ElseIf akPotion.IsPoison()
		Return TraitPoison
	EndIf

	MagicEffect Main = akPotion.GetNthEffectMagicEffect(akPotion.GetCostliestEffectIndex())
	If Main
		Int Index = 0
		While Index < RestoreKeywords.Length
			If Main.HasKeyword(RestoreKeywords[Index])
				Return TraitRestore + Index
			EndIf
			Index += 1
		EndWhile
	EndIf
	Return TraitNone
EndFunction
