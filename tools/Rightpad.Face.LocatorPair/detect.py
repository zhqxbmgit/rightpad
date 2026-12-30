# Inserted into an isolated copy of the pinned CPU transport. One image,
# one worker, two independent VIDEO histories. No concurrent inference.
def compare(single, multiple, image, stamp, num, header, digest, send):
    def invoke(task, cap):
        began = ticks()
        result = task.detect_for_video(image, stamp)
        ended = ticks()
        require(isinstance(result, mp.tasks.vision.FaceLandmarkerResult)
                and not result.face_blendshapes and not result.facial_transformation_matrixes)
        faces = result.face_landmarks
        require(len(faces) <= cap)
        status, extra, values, support = corners(faces)
        return (header.raw + coordinates.pack(began, ended, status, extra, *values, *support)
                + digest + bytes((cap, len(faces))))

    if num % 2:
        first = invoke(single, 1)
        second = invoke(multiple, 2)
    else:
        first = invoke(multiple, 2)
        second = invoke(single, 1)
    send(first + second)
