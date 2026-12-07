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
