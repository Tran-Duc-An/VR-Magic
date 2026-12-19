# Hand models

MediaPipe BlazeHand, converted to ONNX by Unity (Apache-2.0):
https://huggingface.co/unity/inference-engine-blaze-hand

- `hand_detector.onnx`: palm detector, input 1x192x192x3 in [0, 1]; outputs boxes (1, 2016, 18), scores (1, 2016, 1).
- `hand_landmarks_detector.onnx`: hand landmarks, input 1x224x224x3 in [0, 1]; outputs 21 image landmarks,
  presence, handedness, 21 world landmarks.

Used by `InferenceHandLandmarkProvider`.
