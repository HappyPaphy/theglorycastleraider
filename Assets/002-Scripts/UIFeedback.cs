using DG.Tweening;
using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum UISelectType
{
    Scale,
    FillPanel
}

public class UIFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
{
    [SerializeField] private UISelectType selectType = UISelectType.Scale;

    [SerializeField] private Vector3 hoverScale = new Vector3(1.1f, 1.1f, 1f);
    [SerializeField] private float scaleSpeed = 10f;
    [SerializeField] private GameObject gameObjectUI;
    [SerializeField] private GameObject text;
    [SerializeField] private Byte alpha = 60;
    [SerializeField] private GameObject activeGameObjectOnHover;
    [SerializeField] private bool isButtonInteractble = true;

    [Header("Custom UI Events")]
    public UnityEvent onHover;
    public UnityEvent onClick;
    public UnityEvent onSelected;

    private bool isSelected = false;

    private Vector3 originalScale;
    private Vector3 targetScale;
    private RectTransform rectTransform;
    private AudioSource audioSource;
    private Image image;
    

    [Header("Sound Settings")]
    [SerializeField] private AudioClip clickSound;

    void Awake()
    {
        if(gameObjectUI != null)
        {
            audioSource = gameObjectUI.GetComponent<AudioSource>();
            rectTransform = gameObjectUI.GetComponent<RectTransform>();
            image = gameObjectUI.GetComponent<Image>();
        }
        else
        {
            audioSource = GetComponent<AudioSource>();
            rectTransform = GetComponent<RectTransform>();
            image = GetComponent<Image>();
        }
    }

    void Start()
    {
        switch (selectType)
        {
            case UISelectType.Scale:
                {
                    originalScale = rectTransform.localScale;
                }
                break;

            case UISelectType.FillPanel:
                {
                    if(text != null)
                        originalScale = text.GetComponent<RectTransform>().localScale;
                }
                break;
        }

        targetScale = originalScale;
    }

    void Update()
    {
        switch(selectType)
        {
            case UISelectType.Scale:
                {
                    rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, targetScale, Time.unscaledDeltaTime * scaleSpeed);
                }
                break;

            case UISelectType.FillPanel:
                {
                    if (text != null)
                        text.GetComponent<RectTransform>().localScale = Vector3.Lerp(text.GetComponent<RectTransform>().localScale, targetScale, Time.unscaledDeltaTime * scaleSpeed);
                }
                break;
        }

        if(activeGameObjectOnHover != null)
        {
            if(isSelected)
            {
                if(!activeGameObjectOnHover.activeInHierarchy)
                {
                    activeGameObjectOnHover.SetActive(true);
                }
            }
            else if(!isSelected)
            {
                if (activeGameObjectOnHover.activeInHierarchy)
                {
                    activeGameObjectOnHover.SetActive(false);
                }
            }
        }
    }

    void LateUpdate()
    {
        switch (GameManager.instance.navigationMode)
        {
            case UINavigtionMode.Select:
                FeedbackUI(isSelected);
                break;

            case UINavigtionMode.Pointer:
                FeedbackUI(isSelected);
                break;
        }
    }

    public void SubmitUI()
    {
        if (clickSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(clickSound);
        }

        onClick?.Invoke();
    }

    public void SelectedUI()
    {
        isSelected = true;
        onHover?.Invoke();
    }

    public void UnSelectedUI()
    {
        isSelected = false;
    }

    private void FeedbackUI(bool isTarget)
    {
        switch(selectType)
        {
            case UISelectType.Scale:
                {
                    Color currentColor = new Color();

                    if(image != null)
                        currentColor = image.color;

                    if (isTarget && EventSystem.current.currentSelectedGameObject == gameObject)
                    {
                        targetScale = hoverScale;
                        currentColor.a = 1.0f;

                        if(image != null)
                            image.color = currentColor;
                    }
                    else
                    {
                        targetScale = originalScale;
                        currentColor.a = alpha / 255f;

                        if (image != null)
                            image.color = currentColor;
                    }
                }
                break;

            case UISelectType.FillPanel:
                {
                    if (isTarget && EventSystem.current.currentSelectedGameObject == gameObject)
                    {

                        if (image != null)
                        {
                            image.DOKill();
                            image.DOFillAmount(1f, 0.125f).SetEase(Ease.OutQuad).SetUpdate(true);
                        }

                        targetScale = hoverScale;
                    }
                    else
                    {
                        if (image != null)
                        {
                            image.DOKill();
                            image.DOFillAmount(0f, 0.125f).SetEase(Ease.OutQuad).SetUpdate(true);
                        }

                        targetScale = originalScale;
                    }
                }
                break;
        }
        
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (GameManager.instance.navigationMode != UINavigtionMode.Pointer) { return; }
        if (!isButtonInteractble) { return; }

        EventSystem.current.SetSelectedGameObject(gameObject);
        SelectedUI();

        // Mouse mode: hovering is what selects, so screens that react to "selected" (details, descriptions,
        // hold-to-confirm) follow the mouse too. (OnSelect skips this in mouse mode.)
        onSelected?.Invoke();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!isButtonInteractble) { return; }
        UnSelectedUI();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isButtonInteractble) { return; }
        SubmitUI();
    }
    public void OnSelect(BaseEventData eventData)
    {
        if (GameManager.instance.navigationMode != UINavigtionMode.Select) { return; }
        if (!isButtonInteractble) { return; }

        // Already being selected (that's why OnSelect runs): selecting again here only logs an error
        if (!EventSystem.current.alreadySelecting && EventSystem.current.currentSelectedGameObject != gameObject)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
        SelectedUI();

        onSelected?.Invoke();
    }

    // SELECTION LOST: Fires when selection moves to another object
    public void OnDeselect(BaseEventData eventData)
    {
        if (!isButtonInteractble) { return; }
        UnSelectedUI();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (!isButtonInteractble) { return; }
        SubmitUI();
    }
}
