namespace TopWorkspace.Data
{
    // Единый цветной вывод в консоль: после строки цвет сбрасывается на серый
    public static class ColorConsole
    {
        public static void Write(ConsoleColor color, string str)
        {
            Console.ForegroundColor = color;
            Console.WriteLine(str);
            Console.ForegroundColor = ConsoleColor.Gray;
        }

        public static void WriteLine(ConsoleColor color, string str)
        {
            Write(color, str);
            Console.WriteLine();
        }
    }
}
