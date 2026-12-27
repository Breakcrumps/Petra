@tool
class_name RemoveFingerBones
extends EditorScript

const KEYWORDS: Array[String] = [
  "thumb", "index", "middle", "ring", "pinky", "little", "finger"
]

func _run() -> void:
  var scene_root: Node = EditorInterface.get_edited_scene_root()

  if scene_root == null:
    push_warning("No active scene found.")
    return

  var deleted_count: int = _delete_matching_bones(scene_root)
  print("Removed ", deleted_count, " PhysicalBone3D nodes.")


func _delete_matching_bones(node: Node) -> int:
  var count: int = 0

  for child in node.get_children():
    count += _delete_matching_bones(child)

  if node is PhysicalBone3D:
    var lower_name: String = node.name.to_lower()
    for kw in KEYWORDS:
      if lower_name.contains(kw):
        print("Deleting: ", node.name)
        node.get_parent().remove_child(node)
        node.queue_free()
        count += 1
        break

  return count
