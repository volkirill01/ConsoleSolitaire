using System.Diagnostics;

namespace ConsoleSolitaire
{
	internal enum CardSide
	{
		Empty,
		Front,
		Back,
	}
	internal enum CardColor
	{
		Red,
		Black,
	}
	internal enum CardSuit
	{
		Hearts,
		Diamonds,
		Clubs,
		Spades,
	}
	internal enum CardRank
	{
		Ace,
		N2,
		N3,
		N4,
		N5,
		N6,
		N7,
		N8,
		N9,
		N10,
		Jack,
		Queen,
		King,
	}

	internal class Card
	{
		internal CardSide Side = CardSide.Front;
		internal CardSuit Suit = CardSuit.Hearts;
		internal CardRank Rank = CardRank.Ace;

		internal Card() { }
		internal Card(CardSide side)
		{
			Side = side;
		}
		internal Card(CardSuit suit, CardRank rank)
		{
			Side = CardSide.Front;
			Suit = suit;
			Rank = rank;
		}

		internal static bool IsSuitsOppositeColor(CardSuit suitA, CardSuit suitB)
		{
			if (suitA == suitB) return false;
			if ((suitA == CardSuit.Hearts || suitA == CardSuit.Diamonds) && (suitB == CardSuit.Hearts || suitB == CardSuit.Diamonds)) return false;
			if ((suitA == CardSuit.Clubs || suitA == CardSuit.Spades) && (suitB == CardSuit.Clubs || suitB == CardSuit.Spades)) return false;
			return true;
		}
		internal static string SideColorToString(CardSide side, bool selected)
		{
			switch (side)
			{
				case CardSide.Front:	return selected ? "\x1b[36m" : "\x1b[37m";
				case CardSide.Back:		return "\x1b[37m";
				case CardSide.Empty:	return "\x1b[90m";
			}
			Debug.Assert(false, "Unknown CardColor");
			return "";
		}
		internal static string SuitColorToString(CardSuit suit)
		{
			switch (suit)
			{
				case CardSuit.Hearts:	return "\x1b[31m";
				case CardSuit.Diamonds:	return "\x1b[31m";
				case CardSuit.Clubs:	return "\x1b[37m";
				case CardSuit.Spades:	return "\x1b[37m";
			}
			Debug.Assert(false, "Unknown CardSuit");
			return "";
		}
		internal static string SuitToString(CardSuit suit)
		{
			switch (suit)
			{
				case CardSuit.Hearts:	return "♥";
				case CardSuit.Diamonds:	return "♦";
				case CardSuit.Clubs:	return "♣";
				case CardSuit.Spades:	return "♠";
			}
			Debug.Assert(false, "Unknown CardSuit");
			return "";
		}
		internal static string RankToString(CardRank rank)
		{
			switch (rank)
			{
				case CardRank.Ace:		return "A";
				case CardRank.N2:		return "2";
				case CardRank.N3:		return "3";
				case CardRank.N4:		return "4";
				case CardRank.N5:		return "5";
				case CardRank.N6:		return "6";
				case CardRank.N7:		return "7";
				case CardRank.N8:		return "8";
				case CardRank.N9:		return "9";
				case CardRank.N10:		return "10";
				case CardRank.Jack:		return "J";
				case CardRank.Queen:	return "Q";
				case CardRank.King:		return "K";
			}
			Debug.Assert(false, "Unknown CardRank");
			return "";
		}

	}
}
