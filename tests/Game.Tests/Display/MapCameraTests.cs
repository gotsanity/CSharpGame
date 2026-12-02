using Game.Tui;

namespace Game.Tests.Display;

public class MapCameraTests
{
    [Fact]
    public void A_map_that_fits_is_centred_whatever_the_focus()
    {
        // A 20-wide map in a 30-wide view starts 5 columns in: screen column 0 shows map column -5.
        Assert.Equal(-5, MapCamera.Origin(mapLength: 20, viewportLength: 30, focus: 0));
        Assert.Equal(-5, MapCamera.Origin(mapLength: 20, viewportLength: 30, focus: 19));
        Assert.Equal(0, MapCamera.Origin(mapLength: 30, viewportLength: 30, focus: 29));
    }

    [Fact]
    public void A_map_larger_than_the_view_scrolls_to_keep_the_focus_in_the_middle()
    {
        Assert.Equal(30, MapCamera.Origin(mapLength: 80, viewportLength: 20, focus: 40));
        Assert.Equal(31, MapCamera.Origin(mapLength: 80, viewportLength: 20, focus: 41));
    }

    [Fact]
    public void A_map_larger_than_the_view_stops_scrolling_at_its_edges()
    {
        Assert.Equal(0, MapCamera.Origin(mapLength: 80, viewportLength: 20, focus: 3));
        Assert.Equal(60, MapCamera.Origin(mapLength: 80, viewportLength: 20, focus: 78));
    }
}
