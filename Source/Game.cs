namespace ConsoleSolitaire
{
	public static class Game
	{
		private static List<List<Card>> m_Deck = new();
		private static List<int> m_DiscoveredDeckDepth = new();
		private static List<Card> m_StockPile = new();
		private static Dictionary<CardSuit, List<Card>> m_CollectedStocks = new();

		private static int m_GameSeed = 0;
		private static int m_PlayTimeSeconds = 0;
		private static int m_Moves = 0;
		private static int m_Stock = 0;
		private static string m_Status = "";

		private static Card? m_SelectedCard = null;

		private struct InputState
		{
			public int MouseX;
			public int MouseY;
			public int[] PresedKeys;
			public bool[] MouseButtonStates;
		}
		private static InputState m_InputState = new();
		private static long m_StartTime;

		private static bool m_Win = false;

		private static void Init()
		{
			Restart();

			Drawer.Setup();
			Draw();
		}
		public static void Run()
		{
			Init();

			while (true)
			{
				while (!m_Win)
				{
					long currentTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
					m_PlayTimeSeconds = (int)(currentTime - m_StartTime);

					(int mouseX, int mouseY, int[] presedKeys, bool[] mouseButtonStates) = Drawer.ReadInput();
					m_InputState.MouseX = mouseX;
					m_InputState.MouseY = mouseY;
					m_InputState.PresedKeys = presedKeys;
					m_InputState.MouseButtonStates = mouseButtonStates;

					if (presedKeys.Length > 0 || mouseButtonStates.Any(x => x))
					{
						Update();
						Draw();
					}
					Drawer.DrawStatusBar(m_PlayTimeSeconds / 60, m_PlayTimeSeconds % 60, m_Moves, m_Stock, m_GameSeed, m_Status);
				}

				// Player won
				Drawer.Clear();
				Drawer.DrawWinScreen(m_PlayTimeSeconds / 60, m_PlayTimeSeconds % 60, m_Moves, m_GameSeed);

				while (m_Win)
				{
					(int mouseX, int mouseY, int[] presedKeys, bool[] mouseButtonStates) = Drawer.ReadInput();
					m_InputState.MouseX = mouseX;
					m_InputState.MouseY = mouseY;
					m_InputState.PresedKeys = presedKeys;
					m_InputState.MouseButtonStates = mouseButtonStates;

					if (presedKeys.Length > 0 || mouseButtonStates.Any(x => x))
						Update();
				}
			}
		}

		private static void RemoveSelectedCardFromGame(Card selectedCard)
		{
			for (int i = 0; i < m_Deck.Count; i++)
			{
				var column = m_Deck[i];
				foreach (var card in column)
				{
					if (selectedCard == card)
					{
						column.Remove(selectedCard);
						m_DiscoveredDeckDepth[i]--;
						if (m_DiscoveredDeckDepth[i] <= 0)
							m_DiscoveredDeckDepth[i] = 1;
						break;
					}
				}
			}
			foreach (var card in m_StockPile)
			{
				if (selectedCard == card)
				{
					m_StockPile.Remove(selectedCard);
					break;
				}
			}
		}
		private static void CheckWinState()
		{
			bool win = true;
			if (m_StockPile.Count > 0)
			{
				win = false;
			}
			else
			{
				foreach (var column in m_Deck)
				{
					if (column.Count > 0)
					{
						win = false;
						break;
					}
				}
			}

			if (win)
				m_Win = true;
		}
		private static void Update()
		{
			bool mouseInsideBoard = !m_Win && m_InputState.MouseX >= 0 && m_InputState.MouseY >= Drawer.CardHeight && m_InputState.MouseY <= Console.WindowHeight - 2 - Drawer.StatusBarHeight; // 2 padding from the bottom, don't now why it is exists...
			bool leftMouseButtonPressed = m_InputState.MouseButtonStates[0];
			bool rightMouseButtonPressed = m_InputState.MouseButtonStates[1];

			bool resetButtonPressed = leftMouseButtonPressed && (m_InputState.MouseX >= 0 && m_InputState.MouseX < "[Restart]".Length && m_InputState.MouseY >= Console.WindowHeight - Drawer.StatusBarHeight && m_InputState.MouseY < Console.WindowHeight - (Drawer.StatusBarHeight - 1));
			if (m_InputState.PresedKeys.Any(x => x == 82) || resetButtonPressed)
			{
				Restart();
				Draw();
				return;
			}
			if (m_Win) return;

			bool stockPressed = leftMouseButtonPressed && (m_InputState.MouseX >= 0 && m_InputState.MouseX < Drawer.CardWidth && m_InputState.MouseY >= 0 && m_InputState.MouseY < Drawer.CardHeight);
			if (stockPressed)
			{
				// Stock pile
				m_Stock = m_Stock - 1;
				if (m_Stock < 0)
					m_Stock = m_StockPile.Count;

				m_Moves++;
				m_SelectedCard = null;
				return;
			}

			bool stockTopPressed = leftMouseButtonPressed && (m_InputState.MouseX >= Drawer.CardWidth && m_InputState.MouseX < (Drawer.CardWidth * 2) && m_InputState.MouseY >= 0 && m_InputState.MouseY < Drawer.CardHeight);
			if (stockTopPressed)
			{
				// Stock top card
				if (m_Stock != m_StockPile.Count)
				{
					if (m_SelectedCard == m_StockPile[m_Stock])
						m_SelectedCard = null;
					else
						m_SelectedCard = m_StockPile[m_Stock];
				}
				return;
			}

			if (mouseInsideBoard && (leftMouseButtonPressed || rightMouseButtonPressed || m_InputState.MouseButtonStates[2] || m_InputState.PresedKeys.Length > 0))
			{
				// Deck columns
				Card? lastSelectedCard = m_SelectedCard;
				Card? selectedCard = null;
				m_SelectedCard = null;

				int lastSelectedColumnIndex = -1;
				int lastSelectedCardIndex = -1;
				for (int i = 0; i < m_Deck.Count && lastSelectedCard != null; i++)
				{
					if (lastSelectedColumnIndex != -1)
						break;

					for (int j = 0; j < m_Deck[i].Count; j++)
					{
						if (m_Deck[i][j] == lastSelectedCard)
						{
							lastSelectedColumnIndex = i;
							lastSelectedCardIndex = j;
							break;
						}
					}
				}
				int selectedColumnIndex = -1;
				int selectedCardIndex = -1;

				int columnIndex = 0;
				foreach (var column in m_Deck)
				{
					int columnStartPosY = Drawer.CardHeight;
					bool mouseInsideColumn = m_InputState.MouseX >= Drawer.CardWidth * columnIndex && m_InputState.MouseX < Drawer.CardWidth * (columnIndex + 1);
					if (mouseInsideColumn)
					{
						selectedColumnIndex = columnIndex;

						// Select card
						for (int i = 0; i < column.Count - 1; i++)
						{
							if (m_DiscoveredDeckDepth[columnIndex] < column.Count - i)
								continue;

							int cardPosY = columnStartPosY + i * Drawer.CollapsedCardHeight;
							bool mouseInsideCard = m_InputState.MouseY >= cardPosY && m_InputState.MouseY < cardPosY + Drawer.CollapsedCardHeight;
							if (mouseInsideCard)
							{
								selectedCard = column[i];
								selectedCardIndex = i;
								break;
							}
						}

						if (column.Count > 0)
						{
							int cardPosY = columnStartPosY + (column.Count - 1) * Drawer.CollapsedCardHeight;
							bool mouseInsideCard = m_InputState.MouseY >= cardPosY && m_InputState.MouseY < cardPosY + Drawer.CardHeight;
							if (mouseInsideCard)
							{
								selectedCard = column[column.Count - 1];
								selectedCardIndex = column.Count - 1;
							}
						}

						if (leftMouseButtonPressed)
							m_SelectedCard = selectedCard;

						if (rightMouseButtonPressed && lastSelectedCard != null)
						{
							if (lastSelectedColumnIndex == -1 && selectedCard != null)
							{
								if (Card.IsSuitsOppositeColor(selectedCard.Suit, lastSelectedCard.Suit))
								{
									if (lastSelectedCard.Rank + 1 == selectedCard.Rank)
									{
										// Drop card from stock pile
										m_Deck[selectedColumnIndex].Add(lastSelectedCard);
										m_DiscoveredDeckDepth[selectedColumnIndex] += 1;

										m_StockPile.Remove(lastSelectedCard);
										m_Status = "";
									}
									else
										m_Status = "Cannot drop: Your card needs to be one rank down.";
								}
								else
									m_Status = "Cannot drop: Your card needs to be of the opposite suit color.";
							}
							else
							{
								// Drop selected pack
								if (selectedCard == null)
								{
									// Empty column
									if (lastSelectedCard.Rank == CardRank.King)
									{
										if (lastSelectedColumnIndex == -1)
										{
											// Drop card from stock pile
											m_Deck[selectedColumnIndex].Add(lastSelectedCard);
											m_DiscoveredDeckDepth[selectedColumnIndex] += 1;

											m_StockPile.Remove(lastSelectedCard);
											m_Status = "";
										}
										else
										{
											// Drop selected pack
											List<Card> selectedPile = m_Deck[lastSelectedColumnIndex].GetRange(lastSelectedCardIndex, m_Deck[lastSelectedColumnIndex].Count - lastSelectedCardIndex);
											m_Deck[lastSelectedColumnIndex].RemoveRange(lastSelectedCardIndex, m_Deck[lastSelectedColumnIndex].Count - lastSelectedCardIndex);
											m_DiscoveredDeckDepth[lastSelectedColumnIndex] = Math.Max(m_DiscoveredDeckDepth[lastSelectedColumnIndex] - selectedPile.Count, 1);

											m_Deck[selectedColumnIndex].AddRange(selectedPile);
											m_DiscoveredDeckDepth[selectedColumnIndex] += selectedPile.Count;
											m_Status = "";
										}
									}
									else
										m_Status = "Cannot drop: Only King card can be dropped to the empty pile.";
								}
								else
								{
									if (Card.IsSuitsOppositeColor(selectedCard.Suit, lastSelectedCard.Suit))
									{
										if (lastSelectedCard.Rank + 1 == selectedCard.Rank)
										{
											List<Card> selectedPile = m_Deck[lastSelectedColumnIndex].GetRange(lastSelectedCardIndex, m_Deck[lastSelectedColumnIndex].Count - lastSelectedCardIndex);
											m_Deck[lastSelectedColumnIndex].RemoveRange(lastSelectedCardIndex, m_Deck[lastSelectedColumnIndex].Count - lastSelectedCardIndex);
											m_DiscoveredDeckDepth[lastSelectedColumnIndex] = Math.Max(m_DiscoveredDeckDepth[lastSelectedColumnIndex] - selectedPile.Count, 1);

											m_Deck[selectedColumnIndex].AddRange(selectedPile);
											m_DiscoveredDeckDepth[selectedColumnIndex] += selectedPile.Count;
											m_Status = "";
										}
										else
											m_Status = "Cannot drop: Your card needs to be one rank down.";
									}
									else
										m_Status = "Cannot drop: Your card needs to be of the opposite suit color.";
								}
							}
							m_Moves++;
							CheckWinState();
						}
					}
					columnIndex++;
				}
				return;
			}

			if (rightMouseButtonPressed && m_SelectedCard != null)
			{
				// Collection bin
				if (m_InputState.MouseX >= Drawer.CardWidth * 3 && m_InputState.MouseX < Drawer.CardWidth * (3 + 4) && m_InputState.MouseY >= 0 && m_InputState.MouseY < Drawer.CardHeight)
				{
					foreach (var (suit, cards) in m_CollectedStocks)
					{
						if (cards.Count == 0 && m_SelectedCard!.Suit == suit && m_SelectedCard.Rank == CardRank.Ace)
						{
							// Collect first Ace
							cards.Add(m_SelectedCard);

							RemoveSelectedCardFromGame(m_SelectedCard);
							m_SelectedCard = null;
							m_Moves++;
							m_Status = "";
							CheckWinState();
							break;
						}
						else if (cards.Count > 0)
						{
							Card lastCollectedCard = cards[cards.Count - 1];
							if (lastCollectedCard.Suit == m_SelectedCard.Suit && lastCollectedCard.Rank + 1 == m_SelectedCard.Rank)
							{
								// Collect card if it is one rank greater by one than last collected card's rank
								cards.Add(m_SelectedCard);

								RemoveSelectedCardFromGame(m_SelectedCard);
								m_SelectedCard = null;
								m_Moves++;
								m_Status = "";
								CheckWinState();
								break;
							}
						}
						else
							m_Status = "Cannot drop: Card can only be dropped on top card of a pile.";
					}
				}
				return;
			}
		}

		private static void Restart()
		{
			m_StartTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

			InitializeRandomDeck();

			m_PlayTimeSeconds = 0;
			m_Moves = 0;
			m_Stock = m_StockPile.Count;
			m_SelectedCard = null;
			m_Win = false;
		}
		private static void InitializeRandomDeck(int seed = 0)
		{
			m_CollectedStocks.Clear();
			m_CollectedStocks.Add(CardSuit.Hearts, []);
			m_CollectedStocks.Add(CardSuit.Clubs, []);
			m_CollectedStocks.Add(CardSuit.Diamonds, []);
			m_CollectedStocks.Add(CardSuit.Spades, []);

			// Create all 52 cards
			List<Card> fullDeck = new List<Card>();
			CardSuit[] suits = { CardSuit.Clubs, CardSuit.Diamonds, CardSuit.Hearts, CardSuit.Spades };
			CardRank[] ranks = { CardRank.Ace, CardRank.N2, CardRank.N3, CardRank.N4, CardRank.N5, CardRank.N6, CardRank.N7, CardRank.N8, CardRank.N9, CardRank.N10, CardRank.Jack, CardRank.Queen, CardRank.King };

		#if false // Single card to test win state
			m_Deck.Clear();
			m_DiscoveredDeckDepth.Clear();
			List<Card> a = new List<Card>();
			a.Add(new Card(CardSuit.Clubs, CardRank.Ace));
			m_Deck.Add(a);
			m_DiscoveredDeckDepth.Add(1);
		#else
			foreach (CardSuit suit in suits)
			{
				foreach (CardRank rank in ranks)
					fullDeck.Add(new Card(suit, rank));
			}
		#endif

		#if true
			// Shuffle using Random with optional seed for reproducibility
			m_GameSeed = seed == 0 ? new Random().Next() : seed;
			Random rng = new Random(m_GameSeed);
			int n = fullDeck.Count;
			while (n > 1)
			{
				n--;
				int k = rng.Next(n + 1);

				Card temp = fullDeck[k];
				fullDeck[k] = fullDeck[n];
				fullDeck[n] = temp;
			}
		#endif

			// Deal to 7 piles (bottom to top in each array)
			m_Deck.Clear();
			m_DiscoveredDeckDepth.Clear();
			int index = 0;
			for (int col = 0; col < 7; col++)
			{
				m_DiscoveredDeckDepth.Add(1);
				m_Deck.Add(new());

				for (int row = 0; row <= col; row++)
				{
					m_Deck[col].Add(fullDeck[index]);
					index++;
				}
			}

			// The remaining cards is stock pile (top at index 0)
			m_StockPile = fullDeck.GetRange(28, 24);
		}

		private static void Draw()
		{
			Drawer.Clear();

			Drawer.DrawCard(m_Stock == 0 ? new Card(CardSide.Empty) : new Card(CardSide.Back), false);
			Drawer.NextColumn();
			Card stockTopCard = m_Stock == m_StockPile.Count ? new Card(CardSide.Empty) : m_StockPile[m_Stock];
			Drawer.DrawCard(stockTopCard, m_SelectedCard == stockTopCard);
			Drawer.NextColumn();
			Drawer.NextColumn();

			Drawer.DrawCard(m_CollectedStocks[CardSuit.Hearts].LastOrDefault(new Card(CardSide.Empty)), false);
			Drawer.NextColumn();
			Drawer.DrawCard(m_CollectedStocks[CardSuit.Clubs].LastOrDefault(new Card(CardSide.Empty)), false);
			Drawer.NextColumn();
			Drawer.DrawCard(m_CollectedStocks[CardSuit.Diamonds].LastOrDefault(new Card(CardSide.Empty)), false);
			Drawer.NextColumn();
			Drawer.DrawCard(m_CollectedStocks[CardSuit.Spades].LastOrDefault(new Card(CardSide.Empty)), false);
			Drawer.NextColumn();

			Drawer.NextRow();

			for (int i = 0; i < m_Deck.Count; i++)
			{
				var column = m_Deck[i];

				Card columnTopCard = column.LastOrDefault(new Card(CardSide.Empty));
				Drawer.DrawCardStack(column, m_DiscoveredDeckDepth[i], m_SelectedCard);
				Drawer.NextColumn();
				Drawer.SetRow(1);
			}

			Drawer.DrawStatusBar(m_PlayTimeSeconds / 60, m_PlayTimeSeconds % 60, m_Moves, m_Stock, m_GameSeed, m_Status);
		}

	}
}
