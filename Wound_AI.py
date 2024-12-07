import streamlit as st
from PIL import Image
import tensorflow as tf
from keras.utils import load_img, img_to_array
import numpy as np
from openai import OpenAI
import pandas as pd
import os
# Path to your CSV file (ensure this is the correct path)
# Load the labels from CSV
labels_csv_path = "./labels.csv"  # Update this path according to your setup
# Check if file exists before attempting to read
if os.path.exists(labels_csv_path):
    try:
        labels_df = pd.read_csv(labels_csv_path, encoding='utf-8')
    except UnicodeDecodeError:
        # Try a different encoding if utf-8 fails
        labels_df = pd.read_csv(labels_csv_path, encoding='ISO-8859-1')
    # Check if the dataframe is valid
    if isinstance(labels_df, pd.DataFrame):
        # Check if 'label' column exists
        if 'label' in labels_df.columns:
            class_labels = labels_df['label'].unique()
        else:
            print("Error: 'label' column not found in the DataFrame.")
            class_labels = None
    else:
        print("Error: labels_df is not a valid DataFrame.")
        class_labels = None
else:
    print(f"Error: The file '{labels_csv_path}' does not exist.")
    class_labels = None
# Function to load and allocate the TFLite model
def load_tflite_model(model_path):
    try:
        interpreter = tf.lite.Interpreter(model_path=model_path)
        interpreter.allocate_tensors()
        return interpreter
    except Exception as e:
        print(f"Error loading TensorFlow Lite model: {e}")
        return None
# Load the TensorFlow Lite model (ensure model exists)
tflite_model_path = "C:/Users/Rishi/Wound_AI/model_optimized.tflite"  # Update model path
if os.path.exists(tflite_model_path):
    interpreter = load_tflite_model(tflite_model_path)
else:
    print(f"Error: The model file '{tflite_model_path}' does not exist.")
    interpreter = None
# Check if the interpreter is loaded successfully
if interpreter is None:
    print("Failed to load the TFLite model.")
else:
    print("Model loaded successfully!")
# Function to preprocess the wound image and generate predictions
def preprocess_image(image_path, target_size=(224, 224)):
    # Open the image
    img = Image.open(image_path)
    # Resize image to the target size
    img = img.resize(target_size)
    # Convert image to numpy array
    img_array = np.array(img)
    # Normalize the image data (if required)
    img_array = img_array / 255.0  # Normalize to [0, 1]
    # Add batch dimension (model expects batch size)
    img_array = np.expand_dims(img_array, axis=0)  # Shape becomes (1, 224, 224, 3)
    return img_array.astype(np.float32)  # Ensure it's the right data type
def get_wound(image_path, interpreter, class_labels):
    # Ensure the interpreter is properly initialized
    if not interpreter:
        raise ValueError("Interpreter is not initialized")
    # Preprocess the image
    img_array = preprocess_image(image_path)
    # Allocate tensors if not already done
    interpreter.allocate_tensors()
    # Get input details from the model
    input_details = interpreter.get_input_details()
    output_details = interpreter.get_output_details()
    # Set the input tensor
    interpreter.set_tensor(input_details[0]['index'], img_array)
    # Run inference
    interpreter.invoke()
    # Get output data
    output_data = interpreter.get_tensor(output_details[0]['index'])
    # Get the predicted label
    predicted_index = np.argmax(output_data)  # Find the index of the max output value
    predicted_label = class_labels[predicted_index]  # Get the label from class_labels
    # GPT-3.5 integration for initial wound diagnosis and treatment
    client = OpenAI(api_key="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")
    completion = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that will help diagnose and treat wounds based on its urgency."},
            {"role": "user", "content": f"Give me the best remedies to solve this type of wound and the medical supplies required to treat it: {predicted_label}"}
        ]
    )
    return predicted_label, completion.choices[0].message.content
# Function to interact with the chatbot
def chat_with_bot(user_message):
    client = OpenAI(api_key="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")
    completion = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that will answer additional questions about the wound diagnosis."},
            {"role": "user", "content": user_message}
        ]
    )
    return completion.choices[0].message.content
# Streamlit App Layout and Aesthetics
st.set_page_config(page_title="AI Wound Diagnosis", layout="centered", initial_sidebar_state="expanded")
# Sidebar Tabs
tab = st.sidebar.radio("Navigate", ["Diagnosis", "About the Product", "Research Paper", "Chatbot"])
# Main Layout and Title for the Diagnosis Tab
if tab == "Diagnosis":
    st.title("AI Wound Diagnosis and Treatment Recommendations")
    st.write("This app uses a deep learning model to diagnose wounds from images and provides GPT-based treatment suggestions.")
    # Columns for better alignment
    col1, col2 = st.columns([2, 1])
    with col1:
        # Image uploader
        #uploaded_image = st.file_uploader("Upload a wound image (JPG, PNG, or JPEG)", type=["jpg", "png", "jpeg"])
        #if uploaded_image is not None:
            # Display uploaded image
           # image = Image.open(uploaded_image)
            #st.image(image, caption='Uploaded Image', use_column_width=True)
            # Save uploaded image to disk temporarily
            #image_path = "temp_image.jpg"
            #with open(image_path, "wb") as f:
                #f.write(uploaded_image.getbuffer())
            # Add spinner for loading indication
        buffer = st.file_uploader("Upload an image")
if buffer:
    with NamedTemporaryFile(delete=False, suffix=".jpg") as temp_file:
        temp_file.write(buffer.getvalue())
        temp_file_path = temp_file.name
        st.success("File uploaded and saved temporarily.")

    # Load and display the image
    try:
        image = Image.open(temp_file_path)
        st.image(image, caption="Uploaded Image", use_column_width=True)
    except Exception as e:
        st.error(f"Error loading image: {e}")
            with st.spinner("Processing image..."):
                if interpreter:
                    prediction, treatment = get_wound(image_path, interpreter, class_labels)
                    # Display results after processing
                    st.success(f"**Diagnosis:** {prediction}")
                    st.subheader("Recommended Treatment")
                    st.write(treatment)
                else:
                    st.error("Failed to load the model or perform inference.")
    with col2:
        st.info("Supported Wound Types:")
        for label in class_labels:
            st.write(f"- {label}")
    st.markdown("---")
    st.write("This project was developed by **Rishi** as part of ongoing research in AI-driven medical assistance.")
# About the Product Tab
elif tab == "About the Product":
    st.title("About the Wound Diagnosis Product")
    st.write("""...""")  # Add the details as per your needs
# Research Paper Tab
elif tab == "Research Paper":
    st.title("Research Paper")
    st.write("For more detailed information, findings, and methodologies, please refer to the research paper.")
    st.markdown("[Click here to view the research paper](https://link_to_your_research_paper)")
# Chatbot Tab
elif tab == "Chatbot":
    st.title("Wound Diagnosis Chatbot")
    st.write("Ask more questions about your wound diagnosis and treatment options.")
    # Input field for user to ask questions
    user_input = st.text_input("Ask a question about the diagnosis or treatment:")
    if st.button("Send"):
        if user_input:
            # Add spinner for loading indication
            with st.spinner("Chatbot is processing..."):
                response = chat_with_bot(user_input)
            # Display chatbot response
            st.write(f"**Chatbot:** {response}")
        else:
            st.warning("Please enter a question before clicking send.")
