using System;
using System.IO;
using Ncl.Common.Core.Preferences;
using Ncl.Common.Core.Xml;
using Xunit;

namespace Ncl.Common.Core.Tests.Preferences
{
    public sealed class PreferenceServiceBaseTests : IDisposable
    {
        private readonly string _directoryA = Directory.CreateTempSubdirectory().FullName;
        private readonly string _directoryB = Directory.CreateTempSubdirectory().FullName;

        public void Dispose()
        {
            Directory.Delete(_directoryA, true);
            Directory.Delete(_directoryB, true);
        }

        [Fact]
        public void SetPreferenceDirectoryPath_WithInvalidate_ShouldLoadAndKeepDestinationValue()
        {
            // Arrange
            Save(_directoryB, 2);
            PreferenceServiceStub service = Save(_directoryA, 1);

            // Act
            service.SetPreferenceDirectoryPath<PreferenceStub>(_directoryB, true);
            service.SaveAllPreferences();

            // Assert
            Assert.Equal(2, service.GetPreference<PreferenceStub>().Value);
            Assert.Equal(2, Load(_directoryB).Value);
        }

        [Fact]
        public void SetPreferenceFilePath_WithInvalidate_ShouldLoadAndKeepDestinationValue()
        {
            // Arrange
            Save(_directoryB, 2);
            PreferenceServiceStub service = Save(_directoryA, 1);

            // Act
            service.SetPreferenceFilePath<PreferenceStub>(Path.Combine(_directoryB, "PreferenceStub.xml"), true);
            service.SaveAllPreferences();

            // Assert
            Assert.Equal(2, service.GetPreference<PreferenceStub>().Value);
            Assert.Equal(2, Load(_directoryB).Value);
        }

        [Fact]
        public void SetPreferenceDirectoryPath_WithoutInvalidate_ShouldKeepCachedValueAndSaveToDestination()
        {
            // Arrange
            PreferenceServiceStub service = Save(_directoryA, 1);
            service.SetPreference(new PreferenceStub { Value = 3 });

            // Act
            service.SetPreferenceDirectoryPath<PreferenceStub>(_directoryB);

            // Assert
            Assert.Equal(3, service.GetPreference<PreferenceStub>().Value);
            service.SaveAllPreferences();
            Assert.Equal(3, Load(_directoryB).Value);
            Assert.Equal(1, Load(_directoryA).Value);
        }

        [Fact]
        public void SetPreferenceFilePath_WithoutInvalidate_ShouldKeepCachedValue()
        {
            // Arrange
            PreferenceServiceStub service = Save(_directoryA, 1);

            // Act
            service.SetPreferenceFilePath<PreferenceStub>(Path.Combine(_directoryB, "settings.xml"));

            // Assert
            Assert.Equal(1, service.GetPreference<PreferenceStub>().Value);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SetPreferencePath_WithUnchangedValueAndExistingDestination_ShouldNotOverwriteDestination(
            bool useDirectoryPath)
        {
            // Arrange
            Save(_directoryB, 2);
            PreferenceServiceStub service = Save(_directoryA, 1);

            // Act
            if (useDirectoryPath)
                service.SetPreferenceDirectoryPath<PreferenceStub>(_directoryB);
            else
                service.SetPreferenceFilePath<PreferenceStub>(Path.Combine(_directoryB, "PreferenceStub.xml"));
            service.SaveAllPreferences();

            // Assert
            Assert.Equal(1, service.GetPreference<PreferenceStub>().Value);
            Assert.Equal(2, Load(_directoryB).Value);
        }

        [Fact]
        public void SetPreferenceDirectoryPath_WithUnchangedValueAndNoDestinationFile_ShouldSaveToDestination()
        {
            // Arrange
            PreferenceServiceStub service = Save(_directoryA, 1);

            // Act
            service.SetPreferenceDirectoryPath<PreferenceStub>(_directoryB);
            service.SaveAllPreferences();

            // Assert
            Assert.Equal(1, Load(_directoryB).Value);
        }

        [Theory]
        [InlineData("settings.xml", "settings.xml")]
        [InlineData("settings.XML", "settings.XML")]
        [InlineData("settings", "settings.xml")]
        public void SetPreferenceFilePath_ShouldEnsureSingleXmlExtension(string fileName, string expected)
        {
            // Arrange
            var service = new PreferenceServiceStub(_directoryA);

            // Act
            service.SetPreferenceFilePath<PreferenceStub>(Path.Combine(_directoryB, fileName));

            // Assert
            Assert.Equal(Path.Combine(_directoryB, expected), service.GetPreferenceFilePath<PreferenceStub>());
        }

        [Fact]
        public void SetPreferenceFilePath_WithNull_ShouldResetToDefaultLocation()
        {
            // Arrange
            var service = new PreferenceServiceStub(_directoryA);
            service.SetPreferenceFilePath<PreferenceStub>(Path.Combine(_directoryB, "settings.xml"));

            // Act
            service.SetPreferenceFilePath<PreferenceStub>(null);

            // Assert
            Assert.Equal(Path.Combine(_directoryA, "PreferenceStub.xml"),
                service.GetPreferenceFilePath<PreferenceStub>());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Default")]
        public void RegisterDefaultPreferences_WithSavedFile_ShouldRegisterPreference(string prefix)
        {
            // Arrange
            Save(_directoryA, 5);
            if (prefix != null)
            {
                File.Move(Path.Combine(_directoryA, "PreferenceStub.xml"),
                    Path.Combine(_directoryA, prefix + "PreferenceStub.xml"));
            }

            var service = new PreferenceServiceStub(_directoryB);

            // Act
            int count = service.RegisterDefaultPreferences(_directoryA, new[] { typeof(PreferenceStub) }, prefix);

            // Assert
            Assert.Equal(1, count);
            Assert.Equal(5, service.GetDefaultPreference<PreferenceStub>().Value);
        }

        private static PreferenceServiceStub Save(string directory, int value)
        {
            var service = new PreferenceServiceStub(directory);
            service.SetPreference(new PreferenceStub { Value = value });
            service.SaveAllPreferences();
            return service;
        }

        private static PreferenceStub Load(string directory)
        {
            return new PreferenceServiceStub(directory).GetPreference<PreferenceStub>();
        }

        public class PreferenceStub : IPreference
        {
            public int Value { get; set; }

            public IPreference Clone() => new PreferenceStub { Value = Value };

            public bool Equals(IPreference other) => other is PreferenceStub stub && stub.Value == Value;

            public Version GetVersion() => new(1, 0);

            public IPreference OnDeserialization() => this;
        }

        private class PreferenceServiceStub : PreferenceServiceBase
        {
            public PreferenceServiceStub(string directory)
            {
                DefaultDirectory = directory;
            }

            public override string DefaultDirectory { get; }

            public override string FallbackDirectory => null;

            protected override IXmlSerializationService XmlSerializationService { get; } =
                new XmlSerializationService();
        }
    }
}
