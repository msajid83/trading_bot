using System.ComponentModel;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.Tests.Mvvm;

public sealed class ObservableObjectTests
{
    private sealed class TestObservable : ObservableObject
    {
        private string? _value;

        public string? Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }
    }

    [Fact]
    public void SetProperty_WithChangedValue_RaisesPropertyChanged()
    {
        var sut = new TestObservable();
        var raised = new List<string?>();
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        sut.Value = "new value";

        raised.Should().ContainSingle().Which.Should().Be(nameof(TestObservable.Value));
    }

    [Fact]
    public void SetProperty_WithSameValue_DoesNotRaisePropertyChanged()
    {
        var sut = new TestObservable { Value = "same" };
        var raised = new List<string?>();
        sut.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        sut.Value = "same";

        raised.Should().BeEmpty();
    }

    [Fact]
    public void SetProperty_UpdatesTheBackingField()
    {
        var sut = new TestObservable();

        sut.Value = "hello";

        sut.Value.Should().Be("hello");
    }

    [Fact]
    public void TestObservable_ImplementsINotifyPropertyChanged()
    {
        var sut = new TestObservable();

        sut.Should().BeAssignableTo<INotifyPropertyChanged>();
    }
}
