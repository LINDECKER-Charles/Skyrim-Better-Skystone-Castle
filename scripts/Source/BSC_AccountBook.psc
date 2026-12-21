ScriptName BSC_AccountBook Extends BSC_Usable
{Accounts of the castle, on the desk of the Company Hall.}

BSC_Household Property Household Auto
Message Property Summary Auto
{Receives, in order: people hired, guests, rents and sales per day, then the rents, tips and sales since the last reading, and the gold in the strongbox.}

Function Use()
	Household.Settle()
	Int Gold = Household.Strongbox.GetItemCount(BSC_Purse.Gold())
	Summary.Show(Household.CountStaff(), Household.CountGuests(), Household.DailyRents(), Household.DailySales(), Household.Rented, Household.Tipped, Household.Sold, Gold)
	Household.CloseAccounts()
EndFunction
