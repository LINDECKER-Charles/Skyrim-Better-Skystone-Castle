ScriptName BSC_GuestRegister Extends BSC_Usable
{Register of the guests, beside the boards of the Company Hall: who stays in each room and what they bring in, or who asks for a room that is free.
It only reads: the days gone by are settled by the accounts on the desk.}

BSC_Household Property Household Auto
{Its rooms, in their order, are the ones of the lists below.}
Message Property Menu Auto
{One button per wing, then one to leave.}
String[] Property Wings Auto
{Title of each wing.}
Int[] Property WingStarts Auto
{Rank of the first room of each wing, from 0.}
String[] Property RoomTitles Auto
{One per room.}
String[] Property Names Auto
{One per guest: room after room, in the order of the guests of each room.}
String[] Property Trades Auto
String[] Property GiftNames Auto
Int Property MostLines = 24 Auto
{A page that would be longer goes on in the next box. A line of terms counts for two, as it may wrap.}

Function Use()
	Int Wing = Menu.Show()
	If Wing < 0 || Wing >= Wings.Length
		Return
	EndIf
	Int Last = Household.Rooms.Length
	If Wing + 1 < WingStarts.Length
		Last = WingStarts[Wing + 1]
	EndIf
	ShowWing(Wings[Wing], WingStarts[Wing], Last)
EndFunction

; Rooms from aiFirst to aiLast, the last one left out, then what all the rooms bring in per day.
Function ShowWing(String asTitle, Int aiFirst, Int aiLast)
	BSC_GuestRoom[] Rooms = Household.Rooms
	; Rank of the first guest of the room in the lists.
	Int Guest = 0
	Int Index = 0
	While Index < aiFirst
		Guest += Rooms[Index].Guests.Length
		Index += 1
	EndWhile

	String Page = asTitle
	Int Lines = 1
	While Index < aiLast
		BSC_GuestRoom Room = Rooms[Index]
		Int Size = 1 + LinesOf(Room)
		If Lines + Size > MostLines
			ShowPage(Page)
			Page = asTitle + ", continued"
			Lines = 1
		EndIf
		Page += "\n\n" + Describe(Room, Index, Guest)
		Lines += Size
		Guest += Room.Guests.Length
		Index += 1
	EndWhile

	If Lines + 3 > MostLines
		ShowPage(Page)
		Page = asTitle + ", continued"
	EndIf
	Debug.MessageBox(Page + "\n\n" + PerDay())
EndFunction

; The game stands still while a box is open: the next one only comes once this one is closed.
Function ShowPage(String asText)
	Debug.MessageBox(asText)
	Utility.Wait(0.1)
EndFunction

Int Function LinesOf(BSC_GuestRoom akRoom)
	If !akRoom.Quarters.IsOwned()
		Return 1
	ElseIf akRoom.Current() >= 0
		Return 3
	EndIf
	Return 1 + 2 * akRoom.Guests.Length
EndFunction

; aiGuest: rank of the first guest of the room in the lists.
String Function Describe(BSC_GuestRoom akRoom, Int aiRoom, Int aiGuest)
	String Title = RoomTitles[aiRoom]
	If !akRoom.Quarters.IsOwned()
		Return Title + ": not built yet"
	EndIf

	Int Living = akRoom.Current()
	If Living >= 0
		Int Lodger = aiGuest + Living
		Return Title + ": " + Names[Lodger] + ", " + Trades[Lodger] + "\n" + Terms(akRoom, Living, Lodger)
	EndIf

	String Text = Title + ": free. Asking for it:"
	Int Index = 0
	While Index < akRoom.Guests.Length
		Int Rank = aiGuest + Index
		Text += "\n" + Names[Rank] + ", " + Trades[Rank] + ": " + Terms(akRoom, Index, Rank)
		Index += 1
	EndWhile
	Return Text
EndFunction

; In gold per day, as the household counts it today: the bard raises the rent, and only the sellers who are hired sell food and drink.
String Function Terms(BSC_GuestRoom akRoom, Int aiIndex, Int aiRank)
	Int Raise = 100
	If Household.Entertainer.IsOwned()
		Raise += Household.EntertainerBonus
	EndIf
	String Text = "rent " + Share(akRoom.Rents[aiIndex], Raise, 100)

	Int Selling = CountSelling()
	If Selling > 0
		Text += ", food and drink " + Share(akRoom.Spendings[aiIndex], Selling, Household.Caterers.Length)
	Else
		Text += ", no food or drink sold"
	EndIf

	Int Tip = akRoom.Tips[aiIndex]
	If Tip > 0
		Text += ", tip up to " + Tip
	Else
		Text += ", no tip"
	EndIf
	Return Text + ". Gift: " + GiftNames[aiRank]
EndFunction

; The household rounds its totals down, room by room the amount may be a little off: it says so.
String Function Share(Int aiAmount, Int aiTimes, Int aiParts)
	Int Product = aiAmount * aiTimes
	String Text = (Product / aiParts) as String
	If Product % aiParts != 0
		Text = "about " + Text
	EndIf
	Return Text
EndFunction

Int Function CountSelling()
	Int Total = 0
	Int Index = Household.Caterers.Length
	While Index > 0
		Index -= 1
		Total += Household.Caterers[Index].IsOwned() as Int
	EndWhile
	Return Total
EndFunction

String Function PerDay()
	BSC_GuestRoom[] Rooms = Household.Rooms
	Int Tips = 0
	Int Index = Rooms.Length
	While Index > 0
		Index -= 1
		Tips += Rooms[Index].AmountOf(Rooms[Index].Tips)
	EndWhile
	Return "All the rooms, per day: " + Household.CountGuests() + " guests, rents " + Household.DailyRents() + " gold, food and drink " + Household.DailySales() + \
		" gold, tips up to " + Tips + " gold."
EndFunction
