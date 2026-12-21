ScriptName BSC_AccountBook Extends BSC_Usable
{Accounts of the castle, on the desk of the Company Hall.}

BSC_Household Property Household Auto
Message Property Summary Auto
{Receives, in order: staff, wages per day, guests, rents per day, gold in the strongbox, wages owed.}

Function Use()
	Household.Settle()
	Int Gold = Household.Strongbox.GetItemCount(BSC_Purse.Gold())
	Summary.Show(Household.CountStaff(), Household.DailyWages(), Household.CountGuests(), Household.DailyRents(), Gold, Household.Debt)
EndFunction
