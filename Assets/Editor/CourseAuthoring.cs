using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VividUnity;

public static class CourseAuthoring
{
    public static void Build(SceneBindings ui, Transform root)
    {
        var layout = JsonUtility.FromJson<WorldcrossAuthoring.Layout>(
            File.ReadAllText("Assets/StreamingAssets/Courses/layout.json"));
        var objects = WorldcrossAuthoring.BuildNodes(layout, ui, root, "Courses");
        foreach (string name in new[] { "CourseResultPage", "CoursePreviousResultLabel", "CourseNextResultLabel" })
            objects[name].SetActive(false);
        ui.courses = ui.gameObject.AddComponent<OriginalCourses>();
        WorldcrossAuthoring.Bind(ui.courses, layout, objects);
        ui.songTransition.courseProgress = objects["CourseTransitionProgress"].GetComponent<OriginalTransitionText>();
        var original = ui.mainMenu.ratingRoot.GetComponent<OriginalRatingDisplay>();
        var rating = objects["CourseRating"].AddComponent<OriginalRatingDisplay>();
        rating.art = original.art; rating.fonts = original.fonts;
        rating.classImage = objects["CourseClassImage"].GetComponent<RawImage>();
        rating.ratingBacking = objects["CourseRatingBacking"].GetComponent<RawImage>();
        rating.star = objects["CourseRatingStar"].GetComponent<RawImage>();
        rating.value = objects["CourseRatingValue"].GetComponent<BitmapText>();
    }
}
