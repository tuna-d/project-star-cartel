using System.Runtime.CompilerServices;

// The simulation test checks where every card is (Game.CardLocations) without making that part of the public seam.
[assembly: InternalsVisibleTo("StarCartel.Tests.EditMode")]
