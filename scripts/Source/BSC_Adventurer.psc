ScriptName BSC_Adventurer Extends BSC_Person
{An adventurer: waits for a contract in the Company Hall, then follows the player when asked, or goes on expeditions with the others.}

BSC_Purchase Property Hall Auto
{Section where they wait.}

Bool Property IsAway = False Auto Hidden
{On an expedition.}

Bool Function IsAround()
	Return !IsAway && (IsOwned() || Hall.IsOwned())
EndFunction

Bool Function IsAvailable()
	Return IsOwned() && !IsAway && !Who.IsPlayerTeammate()
EndFunction

Function SetAway(Bool abAway)
	IsAway = abAway
	Apply()
EndFunction
