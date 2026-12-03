#if HAS_DMS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using UnityEngine;

internal static class DmsDefaultSkinBindingTests
{
    internal static void Run()
    {
        Assembly dmsAssembly = LoadInMemoryDmsFixture();
        ResolveEventHandler resolver = (sender, args) => args.Name.StartsWith("DressMySlugcat,", StringComparison.Ordinal) ? dmsAssembly : null;
        AppDomain.CurrentDomain.AssemblyResolve += resolver;
        Type definitionsType = dmsAssembly.GetType("DressMySlugcat.SpriteDefinitions", true);
        Type pluginType = dmsAssembly.GetType("DressMySlugcat.Plugin", true);
        Type sheetType = dmsAssembly.GetType("DressMySlugcat.SpriteSheet", true);
        Type customizationType = dmsAssembly.GetType("DressMySlugcat.Customization", true);
        Type spriteType = dmsAssembly.GetType("DressMySlugcat.CustomSprite", true);
        Type tailType = dmsAssembly.GetType("DressMySlugcat.CustomTail", true);
        IList defaults = NewList(customizationType);
        IList sheets = NewList(sheetType);
        definitionsType.GetField("SlugcatDefaults").SetValue(null, defaults);
        pluginType.GetField("SpriteSheets").SetValue(null, sheets);

        Type bindingType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.DmsDefaultSkinBinding", true);
        MethodInfo register = bindingType.GetMethod("TryRegister", BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo remove = bindingType.GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic);
        MethodInfo getDefault = definitionsType.GetMethod("GetSlugcatDefault", new[] { typeof(string), typeof(int) });

        try
        {
            False((bool)register.Invoke(null, new object[] { null }), "missing DMS remains optional");
            False((bool)register.Invoke(null, new object[] { dmsAssembly }), "missing skin must not register");
            Equal(0, defaults.Count, "missing skin leaves defaults untouched");

            object skin = Activator.CreateInstance(sheetType);
            SetField(skin, "ID", "local.theradiance.skin");
            SetField(skin, "AvailableSpriteNames", new List<string> { "HEAD", "FACE", "BODY", "ARMS", "HIPS", "LEGS", "TAIL", "PIXEL", "FACESCAR" });
            sheets.Add(skin);
            True((bool)register.Invoke(null, new object[] { dmsAssembly }), "skin readiness enables registration");
            Equal(4, defaults.Count, "defaults registered for player slots zero through three");
            object[] initialRecords = new object[4];
            for (int i = 0; i < initialRecords.Length; i++) initialRecords[i] = getDefault.Invoke(null, new object[] { "Radiance", i });
            object created = getDefault.Invoke(null, new object[] { "Radiance", 0 });
            for (int playerNumber = 0; playerNumber <= 3; playerNumber++)
                True(getDefault.Invoke(null, new object[] { "Radiance", playerNumber }) != null, "default exists for player " + playerNumber);
            Same(created, getDefault.Invoke(null, new object[] { "Radiance", 8 }), "players above three use player-zero default");
            IList createdSprites = (IList)GetField(created, "CustomSprites");
            Equal(8, createdSprites.Count, "only eight standard sprite slots are assigned");
            False(ContainsSprite(createdSprites, "FACESCAR"), "DLC-specific sprite slot is not assigned");
            Equal("local.theradiance.skin", GetField(createdSprites[0], "SpriteSheetID"), "default references local skin");
            True((bool)register.Invoke(null, new object[] { dmsAssembly }), "repeat registration succeeds");
            Equal(4, defaults.Count, "repeat registration remains idempotent");
            for (int i = 0; i < initialRecords.Length; i++) Same(initialRecords[i], getDefault.Invoke(null, new object[] { "Radiance", i }), "repeat registration preserves record " + i);
            defaults.Remove(initialRecords[2]);
            True((bool)register.Invoke(null, new object[] { dmsAssembly }), "partial record loss recovers");
            Equal(4, defaults.Count, "partial recovery replaces the owned set without duplicates");
            for (int i = 0; i < initialRecords.Length; i++)
            {
                False(ContainsReference(defaults, initialRecords[i]), "partial recovery removes old owned record " + i);
                initialRecords[i] = getDefault.Invoke(null, new object[] { "Radiance", i });
            }
            True((bool)register.Invoke(null, new object[] { dmsAssembly }), "repaired records are idempotent");
            Equal(4, defaults.Count, "repaired registration remains one set");

            object white = NewCustomization(customizationType, "White", 0);
            defaults.Add(white);
            object save = NewCustomization(customizationType, "Radiance", 0);
            IList savedSprites = (IList)GetField(save, "CustomSprites");
            object selectedHead = Activator.CreateInstance(spriteType);
            SetField(selectedHead, "Sprite", "HEAD");
            SetField(selectedHead, "SpriteSheetID", "friend.skin");
            SetField(selectedHead, "Enforce", false);
            SetField(selectedHead, "ColorHex", "#123456");
            savedSprites.Add(selectedHead);
            object customTail = GetField(save, "CustomTail");
            SetField(customTail, "CustTailShape", true);
            SetField(customTail, "Length", 123f);
            SetField(customTail, "Wideness", 4f);
            SetField(customTail, "Roundness", 0.7f);
            SetField(customTail, "Lift", 8f);
            SetField(customTail, "ColorHex", "#654321");

            Type saveManagerType = dmsAssembly.GetType("DressMySlugcat.SaveManager", true);
            IList savedCustomizations = NewList(customizationType);
            savedCustomizations.Add(save);
            saveManagerType.GetField("Customizations").SetValue(null, savedCustomizations);
            MethodInfo forCustomization = customizationType.GetMethod("For", new[] { typeof(string), typeof(int), typeof(bool) });
            object merged = forCustomization.Invoke(null, new object[] { "Radiance", 0, true });

            IList mergedSprites = (IList)GetField(merged, "CustomSprites");
            Equal(8, mergedSprites.Count, "defaults fill remaining sprite slots without replacing the selected slot");
            object mergedHead = FindSprite(mergedSprites, "HEAD");
            Equal("friend.skin", GetField(mergedHead, "SpriteSheetID"), "existing sprite choice survives DMS merge");
            Equal("#123456", GetField(mergedHead, "ColorHex"), "existing sprite color survives DMS merge");
            Equal(false, GetField(mergedHead, "Enforce"), "existing enforcement choice survives DMS merge");
            object mergedTail = GetField(merged, "CustomTail");
            Equal(true, GetField(mergedTail, "CustTailShape"), "selected custom tail shape survives DMS merge");
            Near(123, (float)GetField(mergedTail, "Length"), "selected tail length survives DMS merge");
            Near(4, (float)GetField(mergedTail, "Wideness"), "selected tail width survives DMS merge");
            Near(0.7, (float)GetField(mergedTail, "Roundness"), "selected tail roundness survives DMS merge");
            Near(8, (float)GetField(mergedTail, "Lift"), "selected tail lift survives DMS merge");
            Equal("#654321", GetField(mergedTail, "ColorHex"), "selected tail color survives DMS merge");
            Same(white, getDefault.Invoke(null, new object[] { "White", 0 }), "other slugcat default remains unchanged");
            sheets.Clear();
            False((bool)register.Invoke(null, new object[] { dmsAssembly }), "disappeared skin makes retry fail");
            Equal(1, defaults.Count, "retry with missing skin removes only owned defaults");
            Same(white, defaults[0], "missing skin leaves unrelated defaults untouched");
            sheets.Add(skin);
            True((bool)register.Invoke(null, new object[] { dmsAssembly }), "skin reload permits re-registration");
            Equal(5, defaults.Count, "reloaded skin restores defaults alongside third-party entry");

            remove.Invoke(null, new object[] { dmsAssembly });
            Equal(1, defaults.Count, "remove only drops this integration's records");
            Same(white, defaults[0], "third-party default survives removal");
            remove.Invoke(null, new object[] { dmsAssembly });
            Equal(1, defaults.Count, "removal is idempotent");


        }
        finally
        {
            remove.Invoke(null, new object[] { dmsAssembly });
        }
    }

    private static Assembly LoadInMemoryDmsFixture()
    {
        string path = Environment.GetEnvironmentVariable("DMS_ASSEMBLY_PATH");
        if (string.IsNullOrEmpty(path)) path = @"D:\SteamLibrary\steamapps\workshop\content\312520\2948971756\newest\plugins\DressMySlugcat.dll";
        using (var image = new MemoryStream(File.ReadAllBytes(path)))
        using (AssemblyDefinition dms = AssemblyDefinition.ReadAssembly(image, new ReaderParameters { InMemory = true }))
        {
            TypeDefinition saveManager = dms.MainModule.GetType("DressMySlugcat.SaveManager");
            MethodDefinition cctor = saveManager.Methods.First(method => method.IsConstructor && method.IsStatic);
            cctor.Body.Instructions.Clear();
            cctor.Body.ExceptionHandlers.Clear();
            cctor.Body.Variables.Clear();
            cctor.Body.InitLocals = false;
            cctor.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));

            TypeDefinition customTail = dms.MainModule.GetType("DressMySlugcat.CustomTail");
            MethodDefinition colorGetter = customTail.Properties.First(property => property.Name == "Color").GetMethod;
            var colorType = dms.MainModule.ImportReference(typeof(Color));
            var colorCtor = dms.MainModule.ImportReference(typeof(Color).GetConstructor(new[] { typeof(float), typeof(float), typeof(float), typeof(float) }));
            var colorLocal = new VariableDefinition(colorType);
            colorGetter.Body.Variables.Clear();
            colorGetter.Body.Variables.Add(colorLocal);
            colorGetter.Body.Instructions.Clear();
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldloca_S, colorLocal));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldc_R4, 1f));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldc_R4, 0f));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldc_R4, 0f));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldc_R4, 1f));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Call, colorCtor));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ldloc_0));
            colorGetter.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));

            using (var output = new MemoryStream())
            {
                dms.Write(output);
                return Assembly.Load(output.ToArray());
            }
        }
    }

    private static IList NewList(Type elementType) => (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
    private static object NewCustomization(Type type, string slugcat, int playerNumber)
    {
        object customization = Activator.CreateInstance(type);
        SetField(customization, "Slugcat", slugcat);
        SetField(customization, "PlayerNumber", playerNumber);
        return customization;
    }
    private static object FindSprite(IList sprites, string name)
    {
        foreach (object sprite in sprites) if (Equals(GetField(sprite, "Sprite"), name)) return sprite;
        throw new Exception("missing sprite slot " + name);
    }
    private static bool ContainsReference(IList list, object value) { foreach (object item in list) if (ReferenceEquals(item, value)) return true; return false; }
    private static bool ContainsSprite(IList sprites, string name)
    {
        foreach (object sprite in sprites) if (Equals(GetField(sprite, "Sprite"), name)) return true;
        return false;
    }
    private static object GetField(object instance, string name) => instance.GetType().GetField(name).GetValue(instance);
    private static void SetField(object instance, string name, object value) => instance.GetType().GetField(name).SetValue(instance, value);
    private static void True(bool value, string message) { if (!value) throw new Exception(message); }
    private static void False(bool value, string message) => True(!value, message);
    private static void Equal(int expected, int actual, string message) { if (expected != actual) throw new Exception($"{message}: expected {expected}, got {actual}"); }
    private static void Equal(object expected, object actual, string message) { if (!Equals(expected, actual)) throw new Exception($"{message}: expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual, string message) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"{message}: expected {expected}, got {actual}"); }
    private static void Same(object expected, object actual, string message) { if (!ReferenceEquals(expected, actual)) throw new Exception($"{message}: references differ"); }
}
#endif
