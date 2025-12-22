using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ConsoleSolitaire
{
	internal static class Drawer
	{
		internal const int MaxCardsInRow = 7;
		internal const int MaxCardsInStack = 7 + 12; // 7 initial max stack, 12 all ranks
		internal const int CardWidth = 7;
		internal const int CardHeight = 5;
		internal const int CollapsedCardHeight = 1;
		internal const int StatusBarHeight = 3;

		private static int m_CurrentColumn = 0;
		private static int CursorColumnPos => m_CurrentColumn * CardWidth + 1;

		private const int MF_BYCOMMAND = 0x00000000;
		private const int SC_MINIMIZE = 0xF020;
		private const int SC_MAXIMIZE = 0xF030;
		private const int SC_SIZE = 0xF000;
		private const int STD_INPUT_HANDLE = -10;
		private const uint ENABLE_EXTENDED_FLAGS = 0x0080;
		private const uint ENABLE_QUICK_EDIT_MODE = 0x0040;
		private const uint ENABLE_MOUSE_INPUT = 0x0010;
		private const int STD_OUTPUT_HANDLE = -11;
		private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

		[DllImport("user32.dll")]
		internal static extern int DeleteMenu(IntPtr hMenu, int nPosition, int wFlags);
		[DllImport("user32.dll")]
		private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);
		[DllImport("kernel32.dll", ExactSpelling = true)]
		private static extern IntPtr GetConsoleWindow();
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern IntPtr GetStdHandle(int nStdHandle);
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
		[DllImport("kernel32.dll")]
		private static extern bool ReadConsoleInput(IntPtr hConsoleInput, [Out] INPUT_RECORD[] lpBuffer, uint nLength, out uint lpNumberOfEventsRead);
		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern uint GetNumberOfConsoleInputEvents(IntPtr hConsoleInput, out uint lpcNumberOfEvents);

		const ushort KEY_EVENT = 0x0001;
		const ushort MOUSE_EVENT = 0x0002;

		const uint LEFT_BUTTON_PRESSED = 0x0001;
		const uint RIGHT_BUTTON_PRESSED = 0x0002;
		const uint MIDDLE_BUTTON_PRESSED = 0x0004;

		[StructLayout(LayoutKind.Explicit)]
		struct INPUT_RECORD
		{
			[FieldOffset(0)] public ushort EventType;
			[FieldOffset(2)] public char Padding; // Align to 4 bytes
			[FieldOffset(4)] public KEY_EVENT_RECORD KeyEvent;
			[FieldOffset(4)] public MOUSE_EVENT_RECORD MouseEvent;
		}

		[StructLayout(LayoutKind.Sequential)]
		struct KEY_EVENT_RECORD
		{
			public bool bKeyDown;
			public ushort wRepeatCount;
			public ushort wVirtualKeyCode;
			public ushort wVirtualScanCode;
			public char UnicodeChar;
			public uint dwControlKeyState;
		}

		[StructLayout(LayoutKind.Sequential)]
		struct MOUSE_EVENT_RECORD
		{
			public COORD dwMousePosition;
			public uint dwButtonState;
			public uint dwControlKeyState;
			public uint dwEventFlags;
		}

		[StructLayout(LayoutKind.Sequential)]
		struct COORD
		{
			public short X;
			public short Y;
		}

		static INPUT_RECORD[] records = new INPUT_RECORD[128];
		static COORD lastMousePos = new COORD();
		static uint lastButtonState = 0;

		internal static void Setup()
		{
			Debug.Assert(CardWidth >= 4, "Card minimum width is 4. 2 corners, rank character, suit character");
			Debug.Assert(CardHeight >= 2, "Card minimum height is 2. 2 corners");
			Debug.Assert(CollapsedCardHeight >= 1, "Collapsed Card minimum height is 1. 1 row of characters");

			// Disable window resizing
			{
				IntPtr handle = GetConsoleWindow();
				IntPtr sysMenu = GetSystemMenu(handle, false);

				Debug.Assert(handle != IntPtr.Zero, "Failed to get console window handle");

				DeleteMenu(sysMenu, SC_MINIMIZE, MF_BYCOMMAND);
				DeleteMenu(sysMenu, SC_MAXIMIZE, MF_BYCOMMAND);
				DeleteMenu(sysMenu, SC_SIZE, MF_BYCOMMAND);
			}
			// Disable mouse input
			{
				IntPtr handle = GetStdHandle(STD_INPUT_HANDLE);
				uint mode = 0;

				Debug.Assert(handle != IntPtr.Zero, "Failed to get console input handle");

				Debug.Assert(GetConsoleMode(handle, out mode), "Failed to get console mode");

				mode |= ENABLE_EXTENDED_FLAGS;
				mode |= ENABLE_MOUSE_INPUT;
				mode &= ~ENABLE_QUICK_EDIT_MODE;

				Debug.Assert(SetConsoleMode(handle, mode), "Failed to set console mode");
			}
			// Enable ANSI/VT processing
			{
				IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
				if (handle != IntPtr.Zero)
				{
					if (GetConsoleMode(handle, out uint mode))
					{
						mode |= ENABLE_VIRTUAL_TERMINAL_PROCESSING;
						SetConsoleMode(handle, mode);
					}
				}
			}

			Console.OutputEncoding = Encoding.UTF8;
			Console.Title = "Console Solitaire";
			Console.CursorVisible = false;

			Console.WindowWidth = CardWidth * MaxCardsInRow;
			Console.WindowHeight = CardHeight + // Top row with hand
								   CollapsedCardHeight * MaxCardsInStack + // Max stack size
								   CardHeight + // Last card in stack
								   1 + // Space
								   1; // Status bar
			Console.BufferWidth = Console.WindowWidth;
			Console.BufferHeight = Console.WindowHeight;
		}

		internal static (int mouseX, int mouseY, int[] presedKeys, bool[] mouseButtonStates) ReadInput()
		{
			IntPtr handle = GetStdHandle(STD_INPUT_HANDLE);
			if (handle == IntPtr.Zero) return (-1, -1, [], new bool[3]);

			if (GetNumberOfConsoleInputEvents(handle, out uint numEvents) == 0 || numEvents == 0)
				return (-1, -1, [], new bool[3]);

			if (!ReadConsoleInput(handle, records, 128, out uint read))
				return (-1, -1, [], new bool[3]);

			List<int> pressedKeysList = new List<int>();
			bool[] pressedButtons = new bool[3]; // 0: left, 1: right, 2: middle
			bool hasInput = false;

			for (int i = 0; i < read; i++)
			{
				if (records[i].EventType == MOUSE_EVENT)
				{
					var mouse = records[i].MouseEvent;
					// Update position on any mouse event
					if (mouse.dwMousePosition.X != lastMousePos.X || mouse.dwMousePosition.Y != lastMousePos.Y)
					{
						lastMousePos = mouse.dwMousePosition;
						hasInput = true;
					}

					// Handle button state changes
					if (mouse.dwEventFlags == 0) // Button press/release event
					{
						uint currentState = mouse.dwButtonState;
						uint newlyPressed = currentState & ~lastButtonState;

						if ((newlyPressed & LEFT_BUTTON_PRESSED) != 0) pressedButtons[0] = true;
						if ((newlyPressed & RIGHT_BUTTON_PRESSED) != 0) pressedButtons[1] = true;
						if ((newlyPressed & MIDDLE_BUTTON_PRESSED) != 0) pressedButtons[2] = true;

						if (newlyPressed != 0) hasInput = true;

						lastButtonState = currentState;
					}
				}
				else if (records[i].EventType == KEY_EVENT)
				{
					var key = records[i].KeyEvent;
					if (key.bKeyDown) // Only key down events
					{
						pressedKeysList.Add(key.wVirtualScanCode);
						hasInput = true;
					}
				}
			}

			int x = lastMousePos.X;
			int y = lastMousePos.Y;

			if (hasInput || pressedKeysList.Count > 0 || pressedButtons.Any(b => b))
				return (x, y, pressedKeysList.ToArray(), pressedButtons);

			return (x, y, [], new bool[3]);
		}

		internal static void NextColumn()
		{
			m_CurrentColumn += 1;
			Console.SetCursorPosition(Math.Min(CardWidth * m_CurrentColumn, CardWidth * MaxCardsInRow - 1), Math.Max(Console.GetCursorPosition().Top - CardHeight, 0));
		}
		internal static void NextRow()
		{
			m_CurrentColumn = 0;
			Console.SetCursorPosition(0, Console.GetCursorPosition().Top + CardHeight);
		}
		internal static void SetRow(int row)
		{
			Debug.Assert(row >= 0);

			Console.SetCursorPosition(Console.GetCursorPosition().Left, CardHeight * row);
		}

		internal static void Clear()
		{
			Console.Clear();
			Console.SetCursorPosition(0, 0);
			m_CurrentColumn = 0;
		}

		internal static void DrawStatusBar(int minutes, int seconds, int moves, int stock, int seed, string status)
		{
			int statusBarPosY = Console.WindowHeight - StatusBarHeight - 1;

			Console.SetCursorPosition(0, statusBarPosY);
			Console.Write($"\x1b[37m{minutes.ToString("00")}:{seconds.ToString("00")}");

			Console.SetCursorPosition(Console.WindowWidth - $"{moves} moves  {stock} stock  {seed} seed".Length, statusBarPosY);
			Console.Write($"\x1b[0m{moves} \x1b[90mmoves  \x1b[0m{stock} \x1b[90mstock  \x1b[0m{seed} \x1b[90mseed\x1b[0m\n");

			Console.Write($"\x1b[2K\x1b[100m\x1b[97m[\x1b[4mR\x1b[24mestart]\u001b[0m      \x1b[90mPickup(LMB) Drop(RMB)\x1b[0m\n");

			//string mousePosDebugStr = $"{lastMousePos.X} {lastMousePos.Y}";
			//Console.SetCursorPosition(Console.WindowWidth - mousePosDebugStr.Length, statusBarPosY + 1);
			//Console.Write($"\x1b[90m{mousePosDebugStr}\x1b[0m\n");

			Console.Write(status);
		}

		internal static void DrawCard(Card card, bool selected)
		{
			StringBuilder cardStr = new();

			if (card.Side == CardSide.Front)
			{
				// Top
				{
					cardStr.Append(Card.SideColorToString(card.Side, selected));
					cardStr.Append("╭");

					cardStr.Append(Card.SuitColorToString(card.Suit));
					cardStr.Append(Card.RankToString(card.Rank));
					cardStr.Append(Card.SuitToString(card.Suit));

					cardStr.Append(Card.SideColorToString(card.Side, selected));

					for (int i = 0; i < CardWidth - 3 - Card.RankToString(card.Rank).Length; i++) // -2 corners, -N rank, -1 suit
						cardStr.Append("─");

					cardStr.Append($"╮\n\x1b[{CursorColumnPos}G");
				}

				// Body
				for (int i = 0; i < CardHeight - 2; i++) // -2 top, bottom
				{
					cardStr.Append("│");

					for (int j = 0; j < CardWidth - 2; j++) // -2 sides
						cardStr.Append(" ");

					cardStr.Append($"│\n\x1b[{CursorColumnPos}G");
				}

				// Bottom
				{
					cardStr.Append("╰");

					for (int i = 0; i < CardWidth - 3 - Card.RankToString(card.Rank).Length; i++) // -2 corners, -N rank, -1 suit
						cardStr.Append("─");

					cardStr.Append(Card.SuitColorToString(card.Suit));
					cardStr.Append(Card.RankToString(card.Rank));
					cardStr.Append(Card.SuitToString(card.Suit));

					cardStr.Append(Card.SideColorToString(card.Side, selected));
					cardStr.Append($"╯\n\x1b[{CursorColumnPos}G");
				}
			}
			else if (card.Side == CardSide.Empty)
			{
				cardStr.Append(Card.SideColorToString(card.Side, selected));

				// Top
				{
					cardStr.Append("╭");

					for (int i = 0; i < CardWidth - 2; i++) // -2 corners
						cardStr.Append("─");

					cardStr.Append($"╮\n\x1b[{CursorColumnPos}G");
				}

				// Body
				for (int i = 0; i < CardHeight - 2; i++) // -2 top, bottom
				{
					cardStr.Append("│");

					for (int j = 0; j < CardWidth - 2; j++) // -2 sides
						cardStr.Append(" ");

					cardStr.Append($"│\n\x1b[{CursorColumnPos}G");
				}

				// Bottom
				{
					cardStr.Append("╰");

					for (int i = 0; i < CardWidth - 2; i++) // -2 corners
						cardStr.Append("─");

					cardStr.Append($"╯\n\x1b[{CursorColumnPos}G");
				}
			}
			else
			{
				cardStr.Append(Card.SideColorToString(card.Side, selected));

				// Top
				{
					cardStr.Append("╭");

					for (int i = 0; i < CardWidth - 2; i++) // -2 corners
						cardStr.Append("─");

					cardStr.Append($"╮\n\x1b[{CursorColumnPos}G");
				}

				// Body
				for (int i = 0; i < CardHeight - 2; i++) // -2 top, bottom
				{
					cardStr.Append("│");

					for (int j = 0; j < CardWidth - 2; j++) // -2 sides
						cardStr.Append("#");

					cardStr.Append($"│\n\x1b[{CursorColumnPos}G");
				}

				// Bottom
				{
					cardStr.Append("╰");

					for (int i = 0; i < CardWidth - 2; i++) // -2 corners
						cardStr.Append("─");

					cardStr.Append($"╯\n\x1b[{CursorColumnPos}G");
				}
			}
			cardStr.Append("\x1b[0m");
			Console.Write(cardStr.ToString());
		}

		internal static void DrawCardStack(List<Card> cards, int discoveredDepth, Card? selectedCard)
		{
			for (int k = 0; k < cards.Count - 1; k++)
			{
				StringBuilder cardStr = new();
				Card card = cards[k];

				cardStr.Append(Card.SideColorToString(card.Side, selectedCard == card));

				// Top
				if (cards.Count - k <= discoveredDepth)
				{
					cardStr.Append("╭");

					cardStr.Append(Card.SuitColorToString(card.Suit));
					cardStr.Append(Card.RankToString(card.Rank));
					cardStr.Append(Card.SuitToString(card.Suit));

					cardStr.Append(Card.SideColorToString(card.Side, selectedCard == card));

					for (int i = 0; i < CardWidth - 3 - Card.RankToString(card.Rank).Length; i++) // -2 corners, -N rank, -1 suit
						cardStr.Append("─");

					cardStr.Append($"╮\n\x1b[{CursorColumnPos}G");
				}
				else
				{
					cardStr.Append("╭");

					for (int i = 0; i < CardWidth - 2; i++) // -2 corners
						cardStr.Append("─");

					cardStr.Append($"╮\n\x1b[{CursorColumnPos}G");
				}
				cardStr.Append(Card.SideColorToString(card.Side, selectedCard == card));

				// Body
				for (int i = 0; i < CollapsedCardHeight - 1; i++) // -1 top
				{
					cardStr.Append("│");

					for (int j = 0; j < CardWidth - 2; j++) // -2 sides
						cardStr.Append(" ");

					cardStr.Append($"│\n\x1b[{CursorColumnPos}G");
				}

				cardStr.Append("\x1b[0m");
				Console.Write(cardStr.ToString());
			}
			Card topCard = cards.LastOrDefault(new Card(CardSide.Empty));
			DrawCard(topCard, topCard == selectedCard);
		}
		internal static void DrawWinScreen(int minutes, int seconds, int moves, int seed)
		{
			string youStr = """
				░██    ░██  ░███████  ░██    ░██
				░██    ░██ ░██    ░██ ░██    ░██
				░██    ░██ ░██    ░██ ░██    ░██
				░██   ░███ ░██    ░██ ░██   ░███
				 ░█████░██  ░███████   ░█████░██
				       ░██                      
				 ░███████                       
				""";
			string wonStr = """
				                                        ░██
				                                        ░██
				░██    ░██    ░██  ░███████  ░████████  ░██
				░██    ░██    ░██ ░██    ░██ ░██    ░██ ░██
				 ░██  ░████  ░██  ░██    ░██ ░██    ░██ ░██
				  ░██░██ ░██░██   ░██    ░██ ░██    ░██    
				   ░███   ░███     ░███████  ░██    ░██ ░██
				""";

			int youIndentX = (Console.WindowWidth - youStr.Split('\n')[0].Length) / 2 + 1;
			int youIndentY = (Console.WindowHeight - (youStr.Split('\n').Length + wonStr.Split('\n').Length)) / 2 - 1;

			int wonIndentX = (Console.WindowWidth - wonStr.Split('\n')[0].Length) / 2 + 1;
			int wonIndentY = youIndentY + wonStr.Split('\n').Length;

			Console.CursorTop = youIndentY;
			foreach (string line in youStr.Split('\n'))
			{
				Console.CursorLeft = youIndentX;
				Console.WriteLine($"\x1b[33m{line}\x1b[0m");
			}
			Console.CursorTop = wonIndentY;
			foreach (string line in wonStr.Split('\n'))
			{
				Console.CursorLeft = wonIndentX;
				Console.WriteLine($"\x1b[33m{line}\x1b[0m");
			}

			DrawStatusBar(minutes, seconds, moves, 0, seed, "");
		}
	}
}
