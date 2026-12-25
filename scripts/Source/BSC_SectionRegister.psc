ScriptName BSC_SectionRegister Extends BSC_UniqueMaster
{Register of one section of the Deep Armory: the one of the entrance, for the pieces of this section alone. What a section shows comes from several chests, each of
which goes on holding what it always held. Its name is the one of the section.}

FormList Property Holders Auto
{The chests that hold its pieces.}
FormList Property Parts Auto
{For each of them, by the same number, the list of its entries that this section shows.}
Message Property ReturnedMessage Auto

; What the count goes by, learned once each time a game is loaded: none of these relies on an initial value.
Form[] Vaults
Int[] Slots ; of each chest in turn, where the pieces of the section stand in it
Int[] Ends ; for each chest, where its slots end
String Title
Int LearnedIn

; Before the player reaches a register.
Event OnCellAttach()
	Learn()
EndEvent

; Buttons, in order: place everything, take everything back, how far the section is, leave.
Function Open(Actor akPlayer)
	Int Choice = Menu.Show()
	If Choice == 0
		PlaceAll(akPlayer, Chests())
	ElseIf Choice == 1
		TakeBack(akPlayer)
	ElseIf Choice == 2
		Int[] Sum = Count()
		Debug.MessageBox(Room() + ": " + Sum[0] + " of " + Sum[1] + " pieces on display.")
	EndIf
EndFunction

Form[] Function Chests()
	Return Holders.ToArray()
EndFunction

String Function Room()
	Learn()
	Return Title
EndFunction

; Which chest took what says nothing here.
String Function Report(String asPlaced)
	Return Parent.Report("")
EndFunction

Function TakeBack(Actor akPlayer)
	Int Index = Holders.GetSize()
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = Holders.GetAt(Index) as BSC_UniqueVault
		If Vault
			Vault.ReturnListed(Parts.GetAt(Index) as FormList, akPlayer)
		EndIf
	EndWhile
	ReturnedMessage.Show()
EndFunction

; How many of its pieces are on display, then how many there are.
Int[] Function Count()
	Learn()
	Int[] Sum = new Int[2]
	Int Index = Vaults.Length
	While Index > 0
		Index -= 1
		BSC_UniqueVault Vault = Vaults[Index] as BSC_UniqueVault
		If Vault
			Int First = 0
			If Index > 0
				First = Ends[Index - 1]
			EndIf
			Vault.CountSlots(Slots, First, Ends[Index], Sum)
		EndIf
	EndWhile
	Return Sum
EndFunction

Function Learn()
	Int Now = 0
	BSC_Works Works = BSC_Works.Get()
	If Works
		Now = Works.Session
	EndIf
	If Vaults && Ends && Slots && Now > 0 && LearnedIn == Now
		Return
	EndIf
	Form[] Found = Holders.ToArray()
	Int[] Places = Utility.CreateIntArray(Records.GetSize()) ; an entry has one record at least
	Int[] Last = Utility.CreateIntArray(Found.Length)
	Int Filled = 0
	Int Index = 0
	While Index < Found.Length
		BSC_UniqueVault Vault = Found[Index] as BSC_UniqueVault
		If Vault
			Filled = Vault.PutSlots(Parts.GetAt(Index) as FormList, Places, Filled)
		EndIf
		Last[Index] = Filled
		Index += 1
	EndWhile
	Title = GetBaseObject().GetName()
	Slots = Places
	Ends = Last
	Vaults = Found
	LearnedIn = Now
EndFunction
