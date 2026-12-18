using System;
using System.Collections.Generic;

namespace GameDevelopmentProject.Quest.Uas
{
    internal enum UasQuestItem
    {
        SampleA,
        SampleB,
        SampleC,
        SampleD,
        SampleE,
        SampleF,
        Antidote,
        DeliveryDevice
    }

    internal enum UasSynthesisResult
    {
        Unavailable,
        NotebookRequired,
        InvalidSelection,
        IncompatibleSamples,
        Crafted
    }

    internal static class UasQuestItems
    {
        public static readonly IReadOnlyList<UasQuestItem> Samples = Array.AsReadOnly(new[]
        {
            UasQuestItem.SampleA, UasQuestItem.SampleB, UasQuestItem.SampleC,
            UasQuestItem.SampleD, UasQuestItem.SampleE, UasQuestItem.SampleF
        });

        public const string DeviceId = "item.delivery-device";

        public static string Id(UasQuestItem item) => item switch
        {
            UasQuestItem.SampleA => "item.sample.cx-a",
            UasQuestItem.SampleB => "item.sample.cx-b",
            UasQuestItem.SampleC => "item.sample.cx-c",
            UasQuestItem.SampleD => "item.sample.cx-d",
            UasQuestItem.SampleE => "item.sample.cx-e",
            UasQuestItem.SampleF => "item.sample.cx-f",
            UasQuestItem.Antidote => "item.chelator-x",
            UasQuestItem.DeliveryDevice => DeviceId,
            _ => throw new ArgumentOutOfRangeException(nameof(item))
        };

        public static bool IsSample(UasQuestItem item) => item >= UasQuestItem.SampleA && item <= UasQuestItem.SampleF;

        public static string Label(UasQuestItem item) => item switch
        {
            UasQuestItem.SampleA => "CX-A",
            UasQuestItem.SampleB => "CX-B",
            UasQuestItem.SampleC => "CX-C",
            UasQuestItem.SampleD => "CX-D",
            UasQuestItem.SampleE => "CX-E",
            UasQuestItem.SampleF => "CX-F",
            UasQuestItem.Antidote => "Chelator-X",
            UasQuestItem.DeliveryDevice => "Delivery Device",
            _ => string.Empty
        };
    }
}
