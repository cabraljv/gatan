namespace Camitan.Game.Board
{
    public interface IBoardGenerator
    {
        BoardDefinition Generate(BoardLayout layout, ulong seed);
    }
}
