using System;
using System.Collections.Generic;
using VividUnity;

public static class VerifyGmlControlFlow
{
    static int checks;
    static GmlNode N(string op,string text="",params GmlNode[] nodes) =>
        new GmlNode {op=op,text=text,nodes=nodes};
    static GmlNode V(string name) => N("name",name);
    static GmlNode D(double value) => new GmlNode {op="number",number=value};
    static GmlNode Set(string name,GmlNode value) => N("assign","=",V(name),value);
    static GmlNode Add(string name,GmlNode value) => N("assign","+=",V(name),value);
    static GmlNode B(string op,GmlNode a,GmlNode b) => N("binary",op,a,b);
    static GmlNode If(GmlNode test,GmlNode body) => N("if","",test,body,N("block"));
    static GmlNode Ret(GmlNode value) => N("return","",value);
    static GmlNode Block(params GmlNode[] nodes) => N("block","",nodes);
    static object Run(GmlRuntime runtime,GmlNode body) =>
        runtime.Invoke(new GmlFunction {parameters=N("parameters"),body=body,
            closure=new GmlEnvironment {self=runtime.cc}},runtime.cc);
    static void Check(bool value,string message)
    {
        checks++;
        if(!value) throw new Exception(message);
    }
    public static void Main(string[] args)
    {
        var parent=new GmlDefinition {name="parent",events=new[] {
            new GmlEvent {name="Other_1",ast=Block(Set("result",D(1)),
                Set("et",V("event_type")),Set("en",V("event_number")))}
        }};
        var child=new GmlDefinition {name="child",parent="parent",events=new[] {
            new GmlEvent {name="Other_1",ast=Block(N("call","",V("event_inherited")),Add("result",D(10)))}
        }};
        var empty=new GmlDefinition {name="empty",parent="parent",events=new GmlEvent[0],
            emptyEvents=new[] {"Other_1"}};
        var item=new GmlDefinition {name="item",events=new GmlEvent[0]};
        var runtime=new GmlRuntime(new GmlLibrary {objects=new[] {parent,child,empty,item}});
        Check(GmlRuntime.Number(Run(runtime,Block(Set("s",D(0)),
            N("for","",Set("i",D(0)),B("<",V("i"),D(6)),Add("i",D(1)),
                Block(If(B("==",V("i"),D(1)),N("continue")),
                    If(B("==",V("i"),D(4)),N("break")),Add("s",V("i")))),Ret(V("s")))))==5,
            "For preserves continue increment and nested break.");
        Check(GmlRuntime.Number(Run(runtime,Block(Set("i",D(0)),Set("s",D(0)),
            N("while","",B("<",V("i"),D(6)),Block(Add("i",D(1)),
                If(B("==",V("i"),D(2)),N("continue")),
                If(B("==",V("i"),D(5)),N("break")),Add("s",V("i")))),Ret(V("s")))))==8,
            "While propagates continue and break.");
        Check(GmlRuntime.Number(Run(runtime,Block(Set("i",D(0)),Set("s",D(0)),
            N("until","",B(">=",V("i"),D(4)),Block(Add("i",D(1)),Add("s",V("i")))),
            Ret(V("s")))))==10,"Until tests after its body.");
        Check(GmlRuntime.Number(Run(runtime,Block(Set("i",D(0)),Set("s",D(0)),
            N("repeat","",D(3),Block(Add("i",D(1)),
                If(B("==",V("i"),D(2)),N("continue")),Add("s",V("i")))),Ret(V("s")))))==4,
            "Repeat preserves continue.");
        Check(GmlRuntime.Number(Run(runtime,Block(Set("i",D(0)),
            N("repeat","",D(4),Block(Add("i",D(1)),
                If(B("==",V("i"),D(2)),Ret(D(7))))),Ret(D(99)))))==7,
            "Return leaves nested loop and function.");
        Check(Run(runtime,Block(N("exit"),Set("unreachable",D(1))))==null &&
            !runtime.cc.ContainsKey("unreachable"),"Exit stops the current function.");
        runtime.Create("item");runtime.Create("item");
        Check(GmlRuntime.Number(Run(runtime,Block(N("declare","count",D(0)),
            N("with","",V("item"),Block(Add("count",D(1)),N("exit"),Add("count",D(10)))),
            Ret(V("count")))))==2,"With consumes exit per instance and preserves the outer scope.");
        Check(GmlRuntime.Number(Run(runtime,Block(N("with","",V("item"),Ret(D(42))),Ret(D(99)))))==42,
            "With propagates return to the function.");
        Check(GmlRuntime.Number(Run(runtime,Block(Set("s",D(0)),
            N("switch","",D(2),
                N("case","",D(1),Add("s",D(1))),
                N("case","",D(2),Add("s",D(2))),
                N("case","",D(3),Block(Add("s",D(3)),N("break"))),
                N("case","",N("default"),Add("s",D(100)))),Ret(V("s")))))==5,
            "Switch preserves fallthrough and consumes break.");
        Check(GmlRuntime.Number(Run(runtime,Block(N("switch","",D(8),
            N("case","",N("default"),Ret(D(9)))),Ret(D(99)))))==9,
            "Switch propagates return from the default case.");
        var instance=runtime.Create("child");
        for(int i=0;i<3;i++) {
            runtime.RunEvent(instance,"Other_1");
            Check(GmlRuntime.Number(instance["result"])==11 &&
                GmlRuntime.Number(instance["et"])==7 && GmlRuntime.Number(instance["en"])==1,
                "Cached inherited dispatch preserves parent context and event numbers.");
        }
        var suppressed=runtime.Create("empty");
        runtime.RunEvent(suppressed,"Other_1");
        Check(!suppressed.ContainsKey("result"),"An empty authored event suppresses its parent.");
        int languageCalls=0,language=1;
        var translation=new NarrativeLocalization(new NarrativeTranslationCatalog {
            entries=new[] {new NarrativeTranslation {source="story",zh="translated",ja="japanese"}}
        },()=> {languageCalls++;return language;});
        Check(translation.Translate("shader_uniform")=="shader_uniform" && languageCalls==0,
            "Non-translatable script literals do not query language settings.");
        Check(translation.Translate("story")=="translated" && languageCalls==1,
            "Dialogue still uses the selected language.");
        language=2;
        Check(translation.Translate("story")=="japanese","Language changes remain live.");
        Console.WriteLine("PASS: "+checks+" GML control flow, event dispatch and localization assertions.");
    }
}
